// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using Microsoft.Win32;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Globalization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    readonly Locale L=new Locale();
    readonly List<Action> labels=new List<Action>();
    string choice="",languagePath,hostLanguage,windowsLanguage;
    string lastOperation="No operation yet";
    Func<string> failureLabel;
    bool deferred;
    long nextLanguageCheck;
    object provider;
    EventInfo changedEvent;
    Delegate changedHandler;
    Button selector;
    static string Native(string code){
        switch(code){
            case "pt-BR":return "Português (Brasil)";
            case "en-US":return "English";
            case "es-ES":return "Español";
            case "fr-FR":return "Français";
            case "de-DE":return "Deutsch";
            case "it-IT":return "Italiano";
            default:return CultureInfo.GetCultureInfo(code).NativeName;
        }
    }
    // Collect fixed captions once, before live readings or profile names are displayed.
    void Register(DependencyObject node){
        var element=node as FrameworkElement;
        if(element==null)return;
        Action<DependencyProperty> bind=property=>{
            var key=L.Key(element.GetValue(property) as string);
            if(key!=null)labels.Add(()=>element.SetCurrentValue(property,L[key]));
        };
        if(element is TextBlock)bind(TextBlock.TextProperty);
        if(element is ContentControl)bind(ContentControl.ContentProperty);
        if(element is HeaderedContentControl)bind(HeaderedContentControl.HeaderProperty);
        bind(FrameworkElement.ToolTipProperty);
        bind(AutomationProperties.NameProperty);
        foreach(var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())Register(child);
    }
    void SetupLanguage(){
        selector=Part<Button>("LanguageChoice");
        Register(shell);
        languagePath=Path.Combine(Path.GetDirectoryName(SettingPath),"language.settings");
        try{
            if(File.Exists(languagePath)){
                var stored=File.ReadAllText(languagePath).Trim();
                if(L.Codes.Contains(stored))choice=stored;
            }
        }catch(IOException){Failure("Language","read","File unavailable");}catch(UnauthorizedAccessException){Failure("Language","read","Access denied");}
        selector.Click+=(sender,e)=>{
            var menu=new ContextMenu{PlacementTarget=selector,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(string code in new[]{""}.Concat(L.Codes)){
                var item=new MenuItem{Header=code==""?L["label.automatic"]:Native(code),IsChecked=choice==code};
                item.Click+=(o,args)=>ChooseLanguage(code);
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        };
        shell.Loaded+=(s,e)=>{AttachHost();RefreshLanguage();};
        shell.Unloaded+=(s,e)=>DetachHost();
        RefreshLanguage();
    }
    void ChooseLanguage(string code){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(languagePath));
            File.WriteAllText(languagePath,code);
        }catch(Exception ex){Failure("Language","save",ex.GetType().Name);Notify(L.Text("Não foi possível salvar a preferência."),Kind.Error);return;}
        choice=code;RefreshLanguage();
    }
    // Optional host API. Do not load a private copy of SimHub's localization provider.
    void AttachHost(){
        if(provider!=null)return;
        try{
            var type=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="WoteverLocalization")
                ?.GetType("WoteverLocalization.LocalizationProvider");
            provider=type?.GetProperty("Instance")?.GetValue(null,null);
            if(provider==null)return;
            changedEvent=type.GetEvent("LanguageChanged");
            if(changedEvent==null)return;
            changedHandler=Delegate.CreateDelegate(changedEvent.EventHandlerType,this,GetType().GetMethod("HostChanged",BindingFlags.Instance|BindingFlags.NonPublic));
            changedEvent.AddEventHandler(provider,changedHandler);
        }catch(Exception){changedHandler=null;}
    }
    void DetachHost(){
        try{if(changedHandler!=null)changedEvent.RemoveEventHandler(provider,changedHandler);}catch(Exception){}
        provider=null;changedHandler=null;
    }
    void HostChanged(object sender,EventArgs args){
        if(!shell.Dispatcher.HasShutdownStarted)shell.Dispatcher.BeginInvoke(new Action(()=>{if(choice=="")RefreshLanguage();}));
    }
    string HostCode(){
        try{
            var language=provider?.GetType().GetProperty("CurrentLanguage")?.GetValue(provider,null);
            var c=language?.GetType().GetProperty("Culture")?.GetValue(language,null) as CultureInfo;
            if(c!=null && c.Name!="")return c.Name;
            if(language!=null && ReferenceEquals(language,provider.GetType().GetProperty("DefaultLanguage")?.GetValue(provider,null)))return "en-US";
        }catch(Exception){}
        return null;
    }
    static string WindowsCode(){
        try{return CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).Name;}
        catch(Exception){return CultureInfo.CurrentUICulture.Name;}
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern ushort GetUserDefaultUILanguage();
    void CheckLanguage(){
        if(deferred && shade.Visibility!=Visibility.Visible){RefreshLanguage();return;}
        if(choice!="" || clock.ElapsedMilliseconds<nextLanguageCheck)return;
        nextLanguageCheck=clock.ElapsedMilliseconds+2500;
        if(provider==null && shell.IsLoaded)AttachHost();
        if(hostLanguage!=HostCode() || windowsLanguage!=WindowsCode())RefreshLanguage();
    }
    void RefreshLanguage(){
        deferred=writing || reading || pending!=null || capture!=null || shade.Visibility==Visibility.Visible;
        if(deferred)return;
        hostLanguage=HostCode();windowsLanguage=WindowsCode();
        ApplyLanguage(choice,hostLanguage,windowsLanguage);
    }
    void ApplyLanguage(string selection,string host,string windows){
        var oldChoice=choose.Content as string;
        bool unmatched=oldChoice==L.Text("Sem perfil  ▾");
        bool multiple=oldChoice==L.Text("Perfis iguais  ▾");
        var previousNotice=L.Reverse(noticeText.Text);
        var testing=diagnosticCards.Visibility==Visibility.Visible;
        L.Select(selection,host,windows);
        foreach(var set in labels)set();
        selector.Content=(selection==""?L["label.automatic"]:Native(L.Code))+"  ▾";
        Part<TextBlock>("LanguageSource").Text=selection!=""?"":Native(L.Code)+" · "+(L.Source=="default"?L["label.default"]:L.Source);
        Part<TextBlock>("ProjectCredit").Text=PluginVersion+"   ·   "+L["ui.independent_open_source_project"];
        Part<TextBlock>("Preference").Text=backup.IsChecked==true?L["usb.enabled_for_all_pedals_on_this_pc"]:L["usb.off_previous_backups_are_kept_writes_are"];
        Part<Button>("Test").Content=testing?L["usb.end_test"]:L["ui.start_test"];
        if(active!=null){
            choose.Content=(active.Length>16?active.Substring(0,15)+"…":active)+"  ▾";choose.ToolTip=active;
        }else{
            choose.Content=unmatched?L.Text("Sem perfil  ▾"):multiple?L.Text("Perfis iguais  ▾"):L.Text("Carregar perfil")+"  ▾";
            choose.ToolTip=L.Text("Escolher um perfil do PC");
        }
        if(previousNotice!=null)noticeText.Text=L[previousNotice];
        if(failureLabel!=null && writeFailure!=null){
            var old=writeFailure;
            writeFailure=failureLabel();
            if(noticeText.Text==old)noticeText.Text=writeFailure;
            if(writeStatus.Text==old)writeStatus.Text=writeFailure;
        }
        if(footer.ToolTip!=null){
            footer.Text=PluginVersion+"    •    Firmware "+(currentFirmware??L["status.unavailable"]);
            footer.ToolTip=currentFirmware==null?L["status.could_not_verify_version_over_usb"]:L["status.version_read_from_pedals_over_usb"];
        }
        foreach(var card in cards)card.Relabel();
        Identify(controller,currentFirmware,loaded);
        ShowState();Responsive();UpdateLinkScreen();RefreshLogStatus();RenderUpdates();RenderPrivacy();
    }
    static readonly Lazy<string> hostVersion=new Lazy<string>(DetectHost);
    static string DetectHost(){
        try{
            using(var process=Process.GetCurrentProcess()){
                var exe=process.MainModule;
                if(exe.ModuleName.StartsWith("SimHub",StringComparison.OrdinalIgnoreCase))
                    return ResolveHost(exe.FileName);
            }
        }catch(Exception){}
        return "Unavailable";
    }
    static string ResolveHost(string executable){
        string dir=Path.GetDirectoryName(executable).TrimEnd('\\');
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
            try{
                using(var baseKey=RegistryKey.OpenBaseKey(hive,view))
                using(var apps=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")){
                    if(apps==null)continue;
                    foreach(string name in apps.GetSubKeyNames()){
                        try{
                            using(var app=apps.OpenSubKey(name)){
                                var title=app?.GetValue("DisplayName") as string;
                                if(title==null || !(title.Equals("SimHub",StringComparison.OrdinalIgnoreCase) ||
                                    title.StartsWith("SimHub version ",StringComparison.OrdinalIgnoreCase)))continue;
                                var location=app.GetValue("InstallLocation") as string;
                                if(string.IsNullOrWhiteSpace(location) || !string.Equals(dir,location.Trim().Trim('"').TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))continue;
                                Version version;
                                if(Version.TryParse(app.GetValue("DisplayVersion") as string,out version) && version.ToString()!="1.0.0.0")return version.ToString();
                            }
                        }catch(Exception){}
                    }
                }
            }catch(Exception){}
        }
        try{
            Version v;
            if(Version.TryParse(FileVersionInfo.GetVersionInfo(executable).ProductVersion,out v) && v.ToString()!="1.0.0.0")return v.ToString();
        }catch(Exception){}
        return "Unavailable";
    }
    internal static string Versions(){
        string host=hostVersion.Value;
        string os=Environment.OSVersion.Version.ToString();
        try{os=FileVersionInfo.GetVersionInfo(Path.Combine(Environment.SystemDirectory,"ntoskrnl.exe")).ProductVersion??os;}catch(Exception){}
        return PluginVersion+Environment.NewLine+"SimHub: "+host+Environment.NewLine+"Windows: "+os;
    }
    string DiagnosticReport(){
        var c=controller;
        return string.Join(Environment.NewLine,new[]{
            Versions(),"Log level: "+(log==null?"Unavailable":log.Level.ToString()),"Dropped events: "+(log?.Dropped??0),
            "Language: "+L.Code+" ("+(choice==""?"Automatic / "+L.Source:"Manual")+")",
            "Controller: "+(c==null?"Unavailable":c.CanQuery?"Compatible with the controller tested on SimJack Ultimate":"Unverified"),
            "USB product: "+(c==null?"Unavailable":c.KnownName?"Simjack Pedals":"Unknown"),
            "VID / PID / revision: "+(c==null?"Unavailable":c.Vid.ToString("X4")+" / "+c.Pid.ToString("X4")+" / "+(c.Revision<0?"Unknown":c.Revision.ToString("X4"))),
            "USB serial: "+(c!=null && PedalWrite.Valid(c.Serial) && c.Serial.Length>4?c.MaskedSerial:"Unavailable"),
            "Firmware: "+(currentFirmware??"Unknown"),"Write access: "+(Writable && loaded?"Validated":"Blocked"),
            "MI_00 axes: "+(online?"OK":"No signal"),"MI_01 sensors: "+(sensors?"OK":"No signal"),
            "Configuration: "+(loaded?"0x0206 / CRC valid":"Not confirmed"),"Last operation: "+lastOperation});
    }
 }
}
