// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    Grid shade;
    Border host;
    TextBlock operation,elapsed;
    ProgressBar pulse;
    RadioButton previousLoad,peakLoad;
    long captureStart,usbStart;
    bool conflict,problem;
    byte[] expectedWrite;
    string protectedSerial;

    T Part<T>(string name) where T:class => (T)shell.FindName(name);
    void SetupOverlay(){
        shade=Part<Grid>("Shade");host=Part<Border>("CardHost");
        operation=Part<TextBlock>("Operation");elapsed=Part<TextBlock>("Elapsed");
        pulse=Part<ProgressBar>("Pulse");
        previousLoad=Part<RadioButton>("PreviousLoad");peakLoad=Part<RadioButton>("PeakLoad");
        previousLoad.Checked+=(s,e)=>ReviewChoice();
        peakLoad.Checked+=(s,e)=>ReviewChoice();
        Part<Button>("Repeat").Click+=(s,e)=>StartCapture();
        Part<Button>("CloseProblem").Click+=(s,e)=>{DismissOverlay();Buttons();};
        Part<Button>("Reconnect").Click+=(s,e)=>{
            DismissOverlay();
            if(online && sensors)_=ReadUsb(true);
            else RestartLink(false);
        };
        Part<Button>("KeepLocal").Click+=(s,e)=>ResolveConflict(true);
        Part<Button>("UseUsb").Click+=(s,e)=>ResolveConflict(false);
    }
    void Overlay(string title,string message,params string[] actions){
        linkScreen.Visibility=Visibility.Collapsed;linkProgress.IsIndeterminate=false;
        Part<DockPanel>("Workspace").IsEnabled=false;
        operation.Text=title;instruction.Text=message;elapsed.Text="";
        strip.Visibility=capture==null?Visibility.Collapsed:Visibility.Visible;
        var row=Part<WrapPanel>("Actions");
        foreach(Button b in row.Children)b.Visibility=actions.Contains(b.Name)?Visibility.Visible:Visibility.Collapsed;
        row.Visibility=actions.Length>0?Visibility.Visible:Visibility.Collapsed;
        pulse.Visibility=actions.Length==0 || capture!=null?Visibility.Visible:Visibility.Collapsed;
        pulse.IsIndeterminate=actions.Length==0;
        shade.Visibility=Visibility.Visible;
        RenderUpdates();
        Part<ScrollViewer>("ModalScroll").ScrollToTop();
    }
    void DismissOverlay(){
        conflict=problem=false;
        pulse.IsIndeterminate=false;
        shade.Visibility=Visibility.Collapsed;strip.Visibility=Visibility.Collapsed;
        Part<DockPanel>("Workspace").IsEnabled=true;UpdateLinkScreen();RenderUpdates();
    }
    void Problem(string title,string message){
        problem=true;
        Overlay(title,message,"CloseProblem","Reconnect");
        Part<Button>("Reconnect").IsEnabled=draining.IsCompleted;
    }
    void ResolveConflict(bool local){
        if(!conflict)return;
        if(!online || !sensors){DismissOverlay();loaded=false;autoRead.Reset();Buttons();return;}
        DismissOverlay();
        if(!local){Set(baseline);MatchUsbProfile();}
        protectedSerial=null;writeReturnSerial=null;writeFailure=null;expectedWrite=null;
        sticky=false;
        Notify(local?L["calibration.local_edits_kept_review_before_writing"]:L["calibration.pedal_settings_loaded"],Kind.Info);
        Changed();
    }
    void Begin(int index){
        if(UsbBlocked)return;
        lock(gate){
            if(!loaded || !online || !sensors || capture!=null || reading || writing || shade.Visibility==Visibility.Visible)return;
            selected=index;tab=index;
            var view=cards[index].View;
            columns.Children.RemoveAt(index);
            columns.Children.Insert(index,new Border());
            host.Child=view;
            cards[index].CaptureMode(true);
            StartCapture();
        }
    }
    void StartCapture(){
        if(UsbBlocked)return;
        lock(gate){
            var card=cards[selected];
            sticky=false;Notify("");
            card.Trial=null;
            if(Logging(Severity.INFO))log.Add(Severity.INFO,Channel(selected)+" calibration started");
            capture=new Calibration(card.Model);
            lostCapture=false;captureStart=clock.ElapsedMilliseconds;lastSample=sequence;
            columns.IsEnabled=read.IsEnabled=drop.IsEnabled=export.IsEnabled=import.IsEnabled=false;
            Part<StackPanel>("LoadChoices").Visibility=Visibility.Collapsed;
            previousLoad.IsChecked=peakLoad.IsChecked=false;
            Overlay(L["calibration.calibrating"]+names[selected],"","Abort","Next");
            next.Content=L["label.finish"];next.Background=Brushes.Orange;
            Buttons();DisplayCapture();
            card.Tick(Joystick.Percent(axes,selected),BitConverter.ToInt16(raw,11-2*selected),card.UsbMin);
        }
    }
    void DisplayCapture(){
        var c=capture;
        if(c==null || c.Frozen)return;
        var card=cards[selected];
        long ms=Calibration.DurationMs-(clock.ElapsedMilliseconds-captureStart);
        if(ms<=0){
            if(c.Moved)Advance();
            else Finish(false,L["calibration.not_enough_movement_in_time_previous_settings"]);
            return;
        }
        int seconds=(int)Math.Ceiling(ms/1000.0);
        elapsed.Text=seconds+" s";
        elapsed.Foreground=pulse.Foreground=seconds<=5?Brushes.Orange:seconds<=10?Brushes.Gold:Brushes.Turquoise;
        pulse.Value=ms/1000.0;
        instruction.Text=L["calibration.release_press_to_the_desired_limit_and"];
        next.IsEnabled=c.Moved;
        bounds.Text=selected==1?L["calibration.previous_load"]+card.FormatLoad(card.Model.Limit)+L["calibration.peak"]+card.FormatLoad(c.Started?c.Peak:0):
            c.Moved?L["calibration.movement_recorded"]:L["calibration.waiting_for_movement"];
        // The changing extrema are only a recording, never a live display scale.
    }
    void ReviewChoice(){
        if(capture==null || !capture.Frozen)return;
        var card=cards[selected];
        try{
            card.Trial=capture.Result(selected==1,previousLoad.IsChecked==true?(double?)card.Model.Limit:null);
            bounds.Text=L["calibration.test_the_new_response_on_the_bar"];
            next.IsEnabled=true;
            card.Tick(online?(double?)Joystick.Percent(axes,selected):null,
                BitConverter.ToInt16(raw,11-2*selected),card.Trial.Min);
        }catch(InvalidOperationException ex){
            card.Trial=capture.Candidate;next.IsEnabled=false;bounds.Text=L.Error(ex.Message);
        }
    }
    void Finish(bool apply,string message){
        if(capture==null)return;
        var card=cards[selected];
        var result=card.Trial;
        card.Trial=null;card.CaptureMode(false);
        host.Child=null;columns.Children.RemoveAt(selected);columns.Children.Insert(selected,card.View);
        lastOperation=apply?"Calibration confirmed locally":"Calibration cancelled";
        if(Logging(Severity.INFO))log.Add(Severity.INFO,Channel(selected)+(apply?" calibration confirmed locally":" calibration cancelled"));
        if(apply && Logging(Severity.DEBUG))log.Add(Severity.DEBUG,Channel(selected)+" calibration ADC min="+result.Min+" max="+result.Max+" filter="+result.Filter+" lower="+result.Bottom+" upper="+result.Top);
        if(apply)card.Load(result);
        capture=null;
        DismissOverlay();
        columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=true;
        Notify(message);report.Text=message;
        Changed();
    }
    void Advance(){
        lock(gate){
            if(capture==null)return;
            if(lostCapture || !online || !sensors || !loaded){protectedSerial=serial;loaded=false;autoRead.Reset();Finish(false,L["usb.signal_lost_capture_cancelled"]);return;}
            if(capture.Frozen){
                if(next.IsEnabled)Finish(true,names[selected]+L["calibration.calibration_ready_select_save_to_pedal_to"]);
            }else if(capture.Freeze()){
                Overlay(L["calibration.review"]+names[selected],L["calibration.calibration_is_only_written_when_you_save"],"Abort","Repeat","Next");
                pulse.Visibility=Visibility.Collapsed;
                next.Content=L["label.confirm"];next.Background=Brushes.Turquoise;
                if(selected==1){
                    var card=cards[1];
                    Part<StackPanel>("LoadChoices").Visibility=Visibility.Visible;
                    previousLoad.Content=L["calibration.keep_previous_load"]+card.FormatLoad(card.Model.Limit);
                    peakLoad.Content=L["calibration.use_recorded_peak"]+card.FormatLoad(capture.Peak);
                    previousLoad.IsChecked=true;
                }
                ReviewChoice();
            }
        }
    }
 }
}
