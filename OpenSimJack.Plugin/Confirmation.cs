// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    StackPanel Summary(byte[] plan,int[] channels){
        var panel=new StackPanel();
        foreach(int i in channels){
            var a=baseline[i];var b=Pedal.Decode(plan,i);
            if(a.SameDeviceSettings(b))continue;
            panel.Children.Add(new TextBlock{Text=names[i],FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=Brushes.Turquoise,Margin=new Thickness(0,14,0,4)});
            Action<string,string,string> row=(name,oldValue,newValue)=>{
                if(oldValue==newValue)return;
                var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
                line.Children.Add(new TextBlock{Text=name,Width=190,Foreground=Brushes.LightGray});
                line.Children.Add(new TextBlock{Text=oldValue+"   →   "+newValue,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});
                panel.Children.Add(line);
            };
            if(i==1)row(L["confirm.maximum_load"],cards[1].FormatLoad(a.Limit),cards[1].FormatLoad(b.Limit));
            if(i!=1 || a.Min!=b.Min || cards[1].FormatLoad(a.Limit)==cards[1].FormatLoad(b.Limit))
                row(L["confirm.calibration_adc"],a.Min+L["card.to"]+a.Max,b.Min+L["card.to"]+b.Max);
            row(L["confirm.lower_zone"],a.Bottom+"%",b.Bottom+"%");
            row(L["confirm.upper_zone"],a.Top+"%",b.Top+"%");
            row(L["card.smoothing"],a.Filter.ToString(),b.Filter.ToString());
            var curves=new[]{L["label.linear"],L["card.s_curve"],L["card.concave"],L["label.convex"],L["label.custom"]};
            row(L["card.response_curve"],curves[a.Type],curves[b.Type]);
            if(b.Type==4 || a.Type==b.Type)
                for(int k=0;k<=10;k++)row(L["confirm.output_at"]+(k*10)+"%",a.Points[k]+"%",b.Points[k]+"%");
        }
        return panel;
    }
    bool ConfirmWrite(StackPanel rows,bool backupEnabled){
        if(confirm.IsChecked!=true)return true;
        var win=BuildConfirmation(rows,backupEnabled);
        return win.ShowDialog()==true;
    }
    MessageBoxResult Question(string message,string title,MessageBoxButton options){
        var win=new Window{Title=title,Owner=Window.GetWindow(shell),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Width=Math.Min(460,SystemParameters.WorkArea.Width*.9),
            Background=new SolidColorBrush(Color.FromRgb(16,20,25)),FontFamily=new FontFamily("Segoe UI"),FontSize=14};
        var panel=new StackPanel{Margin=new Thickness(20)};
        win.Content=panel;
        panel.Children.Add(new TextBlock{Text=message,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        panel.Children.Add(actions);
        var cancel=options==MessageBoxButton.YesNoCancel?MessageBoxResult.Cancel:MessageBoxResult.No;
        var result=cancel;
        Action<string,MessageBoxResult> add=(key,value)=>{
            var b=new Button{Content=L[key],Style=(Style)shell.FindResource(typeof(Button)),Margin=new Thickness(8,16,0,0),MinWidth=70,IsCancel=value==cancel};
            b.Click+=(s,e)=>{result=value;if(win.IsVisible)win.Close();};
            actions.Children.Add(b);
            if(value==cancel)win.Loaded+=(s,e)=>b.Focus();
        };
        add("label.yes",MessageBoxResult.Yes);
        add("label.no",MessageBoxResult.No);
        if(cancel==MessageBoxResult.Cancel)add("ui.cancel",cancel);
        win.ShowDialog();
        return result;
    }
    Window BuildConfirmation(StackPanel rows,bool backupEnabled){
        var win=new Window{Title="OpenSimJack",Owner=Window.GetWindow(shell),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            WindowStyle=WindowStyle.SingleBorderWindow,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Width=510,
            MaxHeight=Math.Min(650,SystemParameters.WorkArea.Height*.9),Background=new SolidColorBrush(Color.FromRgb(16,20,25)),FontFamily=new FontFamily("Segoe UI"),FontSize=14};
        var host=new DockPanel{Margin=new Thickness(22)};
        win.Content=host;
        var title=new TextBlock{Text=L["confirm.confirm_pedal_changes"],FontSize=21,FontWeight=FontWeights.Bold,Foreground=Brushes.White};
        DockPanel.SetDock(title,Dock.Top);host.Children.Add(title);
        var bottom=new StackPanel();
        DockPanel.SetDock(bottom,Dock.Bottom);host.Children.Add(bottom);
        bottom.Children.Add(new TextBlock{Text=L["confirm.the_pc_profile_stays_unchanged_inversion_affects"]+(backupEnabled?L["confirm.automatic_backup_on"]:L["confirm.automatic_backup_off"])+
            L["confirm.close_the_simulator_and_simjack_control_usb"],
            Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,16)});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var style=(Style)shell.FindResource(typeof(Button));
        var cancel=new Button{Style=style,Content=L["ui.cancel"],IsCancel=true,Margin=new Thickness(0,0,10,0)};
        var ok=new Button{Style=style,Content=L["confirm.confirm_write"],Background=Brushes.Turquoise,Foreground=Brushes.Black,FontWeight=FontWeights.SemiBold};
        ok.Click+=(s,e)=>win.DialogResult=true;
        buttons.Children.Add(cancel);buttons.Children.Add(ok);bottom.Children.Add(buttons);
        host.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        win.Loaded+=(s,e)=>cancel.Focus();
        return win;
    }
 }
}
