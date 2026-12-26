// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenSimJack.SDK;

class PreviewChecks {
    static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
    [STAThread] static void Main(string[] args){
        AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
            string file=Path.Combine(@"C:\Program Files (x86)\SimHub",new AssemblyName(e.Name).Name+".dll");
            return File.Exists(file)?Assembly.LoadFrom(file):null;
        };
        var asm=Assembly.LoadFrom("OpenSimJack.Plugin.dll");
        var type=asm.GetType("OpenSimJack.Plugin.Dashboard");
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        bool debug=args[0]=="Debug";
        Require((type.GetMethod("ReadSimulation",BindingFlags.NonPublic|BindingFlags.Static)!=null)==debug,"debug gate");
        Directory.CreateDirectory("OpenSimJack");
        string path=@"OpenSimJack\Debug.json";
        foreach(var scenario in new[]{"missing","disabled","2.4.0","2.5.1","3.0.0","unknown","disconnected","invalid","malformed"}){
            if(scenario!="missing")File.WriteAllText(path,scenario=="malformed"?"{":
                "{\"firmwareSimulation\":{\"enabled\":"+(scenario=="disabled"?"false":"true")+",\"version\":\""+scenario+"\"}}");
            bool simulated=debug && scenario!="missing" && scenario!="disabled";
            string update=scenario=="unknown"?"offline":scenario=="3.0.0"?"none":"0.23.0-beta.10";
            File.WriteAllText(@"OpenSimJack\Updates.json","{\"enabled\":true,\"installed\":\"0.23.0-beta.2\",\"available\":\""+update+"\"}");
            var root=(ScrollViewer)System.Windows.Markup.XamlReader.Load(asm.GetManifestResourceStream("Panel.xaml"));
            ((Image)root.FindName("Mark")).Source=(ImageSource)asm.GetType("OpenSimJack.Plugin.OpenSimJackPlugin")
                .GetMethod("Logo",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
            int starts=0,stops=0;
            Func<CancellationToken,bool,Task> monitor=(token,sensor)=>{
                starts++;
                var done=new TaskCompletionSource<bool>();
                token.Register(()=>{stops++;done.TrySetResult(true);});
                return done.Task;
            };
            var life=new CancellationTokenSource();
            var d=Activator.CreateInstance(type,new object[]{root,life.Token,null,monitor});
            Func<string,object> field=name=>type.GetField(name,flags).GetValue(d);
            Action<bool> visible=v=>type.GetMethod("VisibilityChanged",flags).Invoke(d,new object[]{v});
            Func<string,Button> button=name=>(Button)root.FindName(name);
            Action<string> click=name=>button(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Action<string> draw=name=>{
                root.Measure(new Size(445,710));root.Arrange(new Rect(0,0,445,710));root.UpdateLayout();
                var pic=new RenderTargetBitmap(445,710,96,96,PixelFormats.Pbgra32);pic.Render(root);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pic));
                using(var fs=File.Create(name+".png"))png.Save(fs);
            };
            Require(!(bool)field("updateReady"),"early update check");
            visible(true);
            Require(starts==0 && !(bool)field("updateReady") && ((Grid)root.FindName("PrivacyPrompt")).Visibility==Visibility.Visible,"consent first");
            if(scenario=="missing"){
                foreach(var locale in new[]{"de-DE","es-ES","fr-FR","it-IT","en-US","pt-BR"}){
                    type.GetMethod("ApplyLanguage",flags).Invoke(d,new object[]{locale,null,"en-US"});
                    draw("privacy-"+locale);
                    if(!debug){
                        var consentCard=(Border)root.FindName("ConsentCard");
                        Require(consentCard.ActualHeight<680 && consentCard.ActualHeight-consentCard.Child.RenderSize.Height<=48,"compact consent "+locale);
                        root.Measure(new Size(445,260));root.Arrange(new Rect(0,0,445,260));root.UpdateLayout();
                        var scroll=(ScrollViewer)consentCard.Parent;
                        Require(scroll.ScrollableHeight>0,"scrollable consent "+locale);
                        scroll.ScrollToBottom();root.UpdateLayout();
                        Require(button("PrivacyYes").TranslatePoint(new Point(0,button("PrivacyYes").ActualHeight),root).Y<=260,"reachable consent "+locale);
                        scroll.ScrollToTop();root.UpdateLayout();
                    }
                }
            }
            click(scenario=="missing"?"PrivacyYes":"PrivacyNo");
            var banner=(Border)root.FindName("UpdateBanner");
            Require((banner.Visibility==Visibility.Visible)==(debug && update.StartsWith("0.")),"banner "+scenario);
            if(debug && scenario=="unknown"){
                Require(field("updateMessage")==null,"offline noise");
                click("CheckUpdates");
                Require((string)field("updateMessage")=="updates.failed","manual error");
            }
            if(debug && scenario=="missing"){
                Require(((TextBlock)root.FindName("UpdateTitle")).Text.Contains("beta.10"),"version");
                type.GetMethod("Overlay",flags).Invoke(d,new object[]{"Test","",new string[0]});
                Require(banner.Visibility==Visibility.Collapsed,"overlay");
                type.GetMethod("DismissOverlay",flags).Invoke(d,null);
                Require(banner.Visibility==Visibility.Visible,"restore");
                click("DismissUpdate");visible(false);visible(true);
                Require(banner.Visibility==Visibility.Collapsed,"session dismissal");
                click("CheckUpdates");
                Require(button("SettingsDownload").Visibility==Visibility.Visible && banner.Visibility==Visibility.Collapsed,"settings link");
            }
            Require(starts==(simulated?0:2) && !(bool)field("demo"),"unexpected start "+scenario);
            var label=(TextBlock)root.FindName("PreviewLabel");
            var page=(StackPanel)root.FindName("PedalPage");
            var card=((Array)field("cards")).GetValue(1);
            Func<Pedal> model=()=>(Pedal)card.GetType().GetProperty("Model").GetValue(card,null);
            if(!simulated){
                // Drop a previously active link. Only a user click may start a demo.
                model().Bottom=11;
                model().Target=78;
                type.GetField("loaded",flags).SetValue(d,true);
                type.GetMethod("Refresh",flags).Invoke(d,null);
                Require(!(bool)field("demo") && !page.IsEnabled && starts==2 && stops==0,"disconnect");
            }
            var saved=model().Copy();
            bool valid=simulated && scenario=="2.5.1";
            Require(page.IsEnabled==valid,"edit state "+scenario);
            if(simulated){
                Require(label.Text.Contains(scenario=="malformed"?"invalid":scenario),"banner "+scenario);
                if(scenario=="malformed" || scenario=="invalid"){
                    Require(((TextBlock)root.FindName("LinkHint")).Text.Contains("Debug.json"),"invalid config");
                    Console.WriteLine(args[0]+" "+scenario+" blocked OK");
                    life.Cancel();continue;
                }
                if(scenario=="unknown")Require(button("RetryRead").IsEnabled,"retry");
                if(scenario=="2.4.0" || scenario=="3.0.0")
                    Require(((TextBlock)root.FindName("LinkHint")).Text.Contains(scenario),"warning");
            }
            if(!valid){
                Require(button("EnterDemo").Visibility==Visibility.Visible && button("EnterDemo").IsEnabled,"entry "+scenario);
                if(scenario=="2.4.0"){
                    type.GetMethod("ApplyLanguage",flags).Invoke(d,new object[]{"pt-BR",null,"en-US"});
                    draw("entry");
                    click("Settings");
                    ((Expander)root.FindName("PrivacySection")).IsExpanded=true;
                    click("PrivacyMore");
                    ((ScrollViewer)root.FindName("Body")).ScrollToEnd();
                    draw("privacy-settings");
                    ((Expander)root.FindName("PrivacySection")).IsExpanded=false;
                    ((Expander)root.FindName("UpdatesSection")).IsExpanded=true;
                    ((ScrollViewer)root.FindName("Body")).ScrollToEnd();
                    draw("settings");
                    click("Settings");
                }
                click("EnterDemo");
                Require((bool)field("demo") && stops==starts,"stop "+scenario);
            }
            if(!simulated){
                type.GetField("online",flags).SetValue(d,true);
                type.GetField("sensors",flags).SetValue(d,true);
            }
            visible(false);visible(true);
            Require(page.IsEnabled && starts==stops && !button("ApplyAll").IsEnabled &&
                !button("NewProfile").IsEnabled && !button("Read").IsEnabled,"isolation "+scenario);
            type.GetMethod("Begin",flags).Invoke(d,new object[]{1});
            Require(field("capture")==null,"calibration");
            foreach(string locale in new[]{"de-DE","es-ES","fr-FR","it-IT","en-US","pt-BR"}){
                type.GetMethod("ApplyLanguage",flags).Invoke(d,new object[]{locale,null,"en-US"});
                Require(page.IsEnabled && label.Text.Length>0 && !button("NewProfile").IsEnabled,"language "+locale);
                if(scenario=="2.4.0")draw("demo-"+locale);
            }
            Require(model().Bottom==0 && model().Target==null,"preview inherited edits");
            model().Bottom=24;
            model().Target=120;
            type.GetMethod("Changed",flags).Invoke(d,null);
            Require(!button("ApplyAll").IsEnabled && !button("SaveProfile").IsEnabled,"edit leak");
            if(!valid){
                click("ExitDemo");
                Require(!(bool)field("demo") && !page.IsEnabled && saved.Same(model()) &&
                    starts==(simulated?0:4),"exit "+scenario);
            }
            life.Cancel();
            Console.WriteLine(args[0]+" "+scenario+" OK");
        }
    }
}