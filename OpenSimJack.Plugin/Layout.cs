// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    ScrollViewer shell,body;
    UniformGrid tabs;
    int tab;
    CheckBox confirm,autoRecover;
    TextBlock noticeText;
    Border notice;
    Button dismiss;
    bool sticky;
    readonly DispatcherTimer clearNotice=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
    enum Kind{Info,Success,Warning,Error,Busy}
    void Notify(string message,Kind kind=Kind.Info){
        if(notice==null || (sticky && kind!=Kind.Error))return;
        clearNotice.Stop();
        sticky=kind==Kind.Error;
        notice.Visibility=string.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
        noticeText.Text=message;
        noticeText.Foreground=sticky?Brushes.LightCoral:kind==Kind.Success?Brushes.MediumSpringGreen:
            kind==Kind.Warning?Brushes.Orange:kind==Kind.Busy?Brushes.Turquoise:Brushes.LightSkyBlue;
        dismiss.Visibility=kind==Kind.Busy?Visibility.Collapsed:Visibility.Visible;
        if(!string.IsNullOrEmpty(message) && (kind==Kind.Success || kind==Kind.Info))clearNotice.Start();
    }
    void Responsive(){
        if(shell==null)return;
        double width=shell.ActualWidth>0?shell.ActualWidth:1040;
        bool narrow=width<Channels*305+44;
        bool compact=width<Channels*315+40 || shell.ActualHeight<855;
        if(capture!=null)tab=selected;
        if(tab>=Channels)tab=0;
        columns.Columns=narrow?1:Channels;
        diagnosticCards.Columns=width<Channels*285+64?1:Channels;
        diagnosticCards.Rows=0;
        deviceFields.Columns=width<390?1:width<640?2:3;
        tabs.Visibility=narrow && ((StackPanel)shell.FindName("PedalPage")).Visibility==Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
        tabs.Columns=Channels;
        tabs.IsEnabled=capture==null;
        for(int i=0;i<3;i++){
            var item=(RadioButton)tabs.Children[i];
            item.Visibility=i<Channels?Visibility.Visible:Visibility.Collapsed;
            if(capture!=null)columns.Children[i].Visibility=i<Channels && (!narrow || i==tab)?Visibility.Visible:Visibility.Collapsed;
            cards[i].View.Visibility=i<Channels && (!narrow || i==tab)?Visibility.Visible:Visibility.Collapsed;
            cards[i].Fit(compact);
        }
        ((RadioButton)tabs.Children[tab]).IsChecked=true;
        ((TextBlock)shell.FindName("Brand")).FontSize=width<580?19:27;
        ((Image)shell.FindName("Mark")).Width=width<580?26:40;
        ((TextBlock)shell.FindName("Status")).Visibility=width<450?Visibility.Collapsed:Visibility.Visible;
        choose.MinWidth=width<500?130:170;
        var toolbar=(WrapPanel)shell.FindName("ProfileTools");
        double extra=width-40;
        foreach(Button b in toolbar.Children){
            b.Padding=new Thickness(width<900?7:10,5,width<900?7:10,5);
            b.Margin=new Thickness(0,3,6,3);
            b.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            extra-=b.DesiredSize.Width;
        }
        if(extra>0)applyAll.Margin=new Thickness(Math.Max(0,extra-8),3,6,3);

    }
    void SetupExtras(ScrollViewer root){
        shell=root;body=(ScrollViewer)root.FindName("Body");
        ((Image)root.FindName("SmallLogo")).Source=((Image)root.FindName("Mark")).Source;
        tabs=(UniformGrid)root.FindName("Tabs");
        for(int i=0;i<3;i++){
            int slot=i;
            var button=new RadioButton{Style=(Style)root.FindResource("SectionTab"),Content=names[i],GroupName="pedals"};
            button.Checked+=(s,e)=>{if(tab!=slot){tab=slot;Responsive();body.ScrollToTop();}};
            tabs.Children.Add(button);
        }
        root.SizeChanged+=(s,e)=>Responsive();
        Responsive();
        notice=(Border)root.FindName("Notice");
        noticeText=(TextBlock)root.FindName("NoticeText");
        dismiss=(Button)root.FindName("Dismiss");
        dismiss.Click+=(s,e)=>{sticky=false;Notify("");};
        clearNotice.Tick+=(s,e)=>{clearNotice.Stop();if(!sticky)Notify("");};
        confirm=(CheckBox)root.FindName("Confirm");
        autoRecover=(CheckBox)root.FindName("AutoRecover");
        var lb=(RadioButton)root.FindName("Lb");
        var kg=(RadioButton)root.FindName("Kg");
        var folder=Path.GetDirectoryName(SettingPath);
        Action<ToggleButton,string,bool> bind=(button,file,initial)=>{
            string path=Path.Combine(folder,file+".settings");
            bool current=initial;
            try{
                bool value;
                if(File.Exists(path) && bool.TryParse(File.ReadAllText(path),out value))current=value;
            }catch(Exception ex){Failure("Preferences","file or clipboard",ex.GetType().Name);Notify(L["preferences.could_not_read_preferences"],Kind.Error);}
            button.IsChecked=current;
            button.Click+=(s,e)=>{
                try{
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(path,(button.IsChecked==true).ToString());
                    current=button.IsChecked==true;
                }catch(Exception ex){Failure("Preferences","save",ex.GetType().Name);button.IsChecked=current;Notify(L["preferences.could_not_save_preference"],Kind.Error);}
            };
        };
        bind(confirm,"confirm",true);
        bind(autoRecover,"reconnect",true);
        bind(lb,"pounds",false);
        kg.IsChecked=lb.IsChecked!=true;
        cards[1].Units(lb.IsChecked==true);
        lb.Click+=(s,e)=>{kg.IsChecked=lb.IsChecked!=true;cards[1].Units(lb.IsChecked==true);};
        kg.Click+=(s,e)=>{
            try{Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"pounds.settings"),"False");cards[1].Units(false);}
            catch(Exception ex){Failure("Units","save",ex.GetType().Name);lb.IsChecked=true;Notify(L["preferences.could_not_save_unit"],Kind.Error);}
        };
        ((Button)root.FindName("Browse")).Click+=(s,e)=>{
            try{
                string dir=Path.Combine(folder,"Backups");
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});
            }catch(Exception ex){Failure("Preferences","file or clipboard",ex.GetType().Name);Notify(L["preferences.could_not_open_backup_folder"],Kind.Error);}
        };
        ((Button)root.FindName("CopyInfo")).Click+=(s,e)=>{
            try{
                Clipboard.SetText(DiagnosticReport());
                Notify(L["preferences.english_report_copied_usb_serial_masked"],Kind.Success);
            }catch(Exception ex){Failure("Preferences","file or clipboard",ex.GetType().Name);Notify(L["preferences.could_not_copy_diagnostics"],Kind.Error);}
        };
    }
 }
}
