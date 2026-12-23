// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    readonly EventLog log;
    Button logLevel,openLogs,exportLogs,clearLogs;
    bool logBusy;
    long nextStatus;
    string lastStatus;
    static string Channel(int index)=>index==0?"Throttle":index==1?"Brake":index==2?"Clutch":"All pedals";
    bool Logging(Severity severity)=>log!=null && log.Enabled(severity);
    static string DeviceInfo(ControllerInfo info,string version){
        return "controller="+(info==null?"unknown":info.Vid.ToString("X4")+":"+info.Pid.ToString("X4"))+
            " firmware="+(version??"unknown");
    }
    // Never persist exception messages, input text, profile names, paths or HID serials.
    void Failure(string operation,string stage,string reason,long start=-1,ControllerInfo info=null,string version=null){
        if(!Logging(Severity.ERROR))return;
        log.Add(Severity.ERROR,operation+" failed | "+PluginVersion+" "+DeviceInfo(info??controller,version??currentFirmware)+
            " stage="+stage+" reason="+reason+(start<0?"":" duration_ms="+(clock.ElapsedMilliseconds-start)));
    }
    int previousSignals,failedSignals;
    long offlineAt=-1;
    long partialSince=-1,reconnectedAt=-1;
    bool waitingForReturn,reportedFailure;
    void ResetLinkLog(){
        previousSignals=failedSignals=0;
        offlineAt=partialSince=reconnectedAt=-1;
        waitingForReturn=reportedFailure=false;
    }
    // Called once per UI refresh. A USB removal can invalidate both HID streams separately.
    void ObserveLink(long now){
        int signals=(online?1:0)|(sensors?2:0);
        if(signals!=previousSignals){
            int lost=previousSignals & ~signals;
            if(previousSignals==3){
                waitingForReturn=true;offlineAt=now;
                reconnectedAt=-1;
                if(pending==null && !writing)log?.Add(Severity.WARNING,"USB device disconnected",false);
            }
            if((lost&1)!=0)log?.Add(Severity.DEBUG,"MI_00 axes connection lost");
            if((lost&2)!=0)log?.Add(Severity.DEBUG,"MI_01 sensors connection lost");
            if(signals==3){
                bool returning=waitingForReturn || pending!=null;
                reconnectedAt=returning?now:-1;
                if(returning && offlineAt>=0 && Logging(Severity.DEBUG))
                    log.Add(Severity.DEBUG,"USB offline duration_ms="+(now-offlineAt));
                log?.Add(Severity.INFO,returning?"USB reconnected":"USB connected");
                waitingForReturn=false;
            }
            previousSignals=signals;
        }
        // A missing device is normal. Persistent partial signals or access failures are not.
        int failed=signals==1?2:signals==2?1:0;
        if(signals==0){
            if(axisError==UsbError.USB_FAILURE || axisError==UsbError.USB_TIMEOUT)failed|=1;
            if(sensorError==UsbError.USB_FAILURE || sensorError==UsbError.USB_TIMEOUT)failed|=2;
        }
        if(failed!=failedSignals){
            failedSignals=failed;partialSince=now;reportedFailure=false;
        }
        if(failed!=0 && !reportedFailure && now-partialSince>=3000 && pending==null && !writing){
            reportedFailure=true;
            Failure("USB monitor",failed==1?"MI_00":failed==2?"MI_01":"MI_00+MI_01","Persistent interface failure axes="+(online?UsbError.NONE:axisError)+" sensors="+(sensors?UsbError.NONE:sensorError));
        }
    }
    void RecordReadTime(long start,long finish,bool valid){
        long reconnect=reconnectedAt;
        long loss=offlineAt;
        if(valid)offlineAt=reconnectedAt=-1;
        if(!Logging(Severity.DEBUG))return;
        log.Add(Severity.DEBUG,"USB read duration_ms="+(finish-start));
        if(valid && reconnect>=0 && reconnect<=start)
            {
            log.Add(Severity.DEBUG,"USB initialization duration_ms="+(finish-reconnect));
            if(loss>=0)log.Add(Severity.DEBUG,"USB total recovery duration_ms="+(finish-loss));
        }
    }
    void SetupLogs(){
        logLevel=Part<Button>("LogLevel");openLogs=Part<Button>("OpenLogs");
        exportLogs=Part<Button>("ExportLogs");clearLogs=Part<Button>("ClearLogs");
        logLevel.Click+=(s,e)=>{
            var menu=new ContextMenu{PlacementTarget=logLevel,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(Severity value in Enum.GetValues(typeof(Severity))){
                var item=new MenuItem{Header=value.ToString(),IsChecked=log.Level==value};
                item.Click+=async (a,b)=>await RunLogAction(()=>log.SetLevel(value),null);
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        };
        openLogs.Click+=async (s,e)=>await RunLogAction(()=>{
            Directory.CreateDirectory(log.Folder);
            using(var process=Process.Start(new ProcessStartInfo(log.Folder){UseShellExecute=true})){}
        },null);
        exportLogs.Click+=async (s,e)=>{
            try{
                var dialog=new SaveFileDialog{FileName="OpenSimJack-Diagnostics-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+".zip",
                    Filter="ZIP|*.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=true};
                if(dialog.ShowDialog()!=true)return;
                var target=dialog.FileName;
                var snapshot=DiagnosticReport();
                await RunLogAction(()=>log.Export(target,snapshot),"exported");
            }catch(Exception ex){LogActionError(ex);}
        };
        clearLogs.Click+=async (s,e)=>{
            if(Question(L["log.confirm"],"OpenSimJack",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                await RunLogAction(log.Clear,"cleared");
        };
        RefreshLogStatus();
    }
    void LogActionError(Exception ex){
        Notify(L[ex is UnauthorizedAccessException?"log.denied":ex is IOException?"log.io":"log.failed"],Kind.Error);
    }
    async Task RunLogAction(Action work,string success){
        if(logBusy || log==null)return;
        logBusy=true;RefreshLogStatus();
        try{
            await Task.Run(work);
            if(success!=null){sticky=false;Notify(L["log."+success],Kind.Success);}
        }catch(Exception ex){LogActionError(ex);}
        finally{logBusy=false;RefreshLogStatus();}
    }
    void RefreshLogStatus(){
        if(logLevel==null)return;
        nextStatus=clock.ElapsedMilliseconds+1000;
        bool disabled=log!=null && log.Level==Severity.OFF;
        string state=disabled?"disabled":log==null || log.Unavailable?"unavailable":"active";
        string key=L.Code+state+log?.Level+logBusy;
        if(key==lastStatus)return;
        lastStatus=key;
        logLevel.IsEnabled=openLogs.IsEnabled=exportLogs.IsEnabled=clearLogs.IsEnabled=log!=null && !logBusy;
        Part<TextBlock>("LogHeading").Text=L["log.heading"];
        Part<TextBlock>("LogLabel").Text=L["log.level"];
        Part<TextBlock>("LogDetails").Text=L["log.details"];
        var indicator=Part<TextBlock>("LogState");
        indicator.Text="●  "+L["log."+state];
        indicator.Foreground=disabled?Brushes.Silver:state=="active"?Brushes.MediumSpringGreen:Brushes.Orange;
        logLevel.Content=(log?.Level.ToString()??"—")+"  ▾";
        openLogs.Content=L["log.open"];exportLogs.Content=L["log.export"];clearLogs.Content=L["log.clear"];
    }
 }
}
