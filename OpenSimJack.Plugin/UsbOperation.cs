// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace OpenSimJack.Plugin {
 // Durations are cumulative: a second visit to a phase cannot renew its budget.
 internal sealed class UsbOperation {
    readonly Func<long> now;
    readonly Dictionary<string,long> used=new Dictionary<string,long>();
    readonly object sync=new object();
    long last;
    string phase;
    bool expired;
    public UsbOperation(Func<long> clock,string initial){now=clock;last=now();phase=initial;}
    static string Group(string stage)=>stage=="prepare"?"write":stage;
    static int Budget(string key)=>key=="read"?5000:key=="connect"?15000:10000;
    public volatile int ReadStep;
    public string Phase {get{lock(sync)return phase;}}
    bool Check(){
        long t=now();
        string key=Group(phase);
        long spent;used.TryGetValue(key,out spent);
        used[key]=spent+t-last;last=t;
        expired|=used[key]>=Budget(key);
        return expired;
    }
    public bool Expired {get{lock(sync)return Check();}}
    public void Stage(string name){
        lock(sync){if(!Check()){phase=name;Check();}}
    }
    public string Title(Locale L){
            switch(Phase){
                case "read":return L[ReadStep==0?"link.detecting":ReadStep==1?"link.firmware":"link.loading"];
                case "prepare":return L["device.preparing_settings"];
                case "write":return L["device.writing_to_pedals"];
                case "connect":return L["device.waiting_for_usb_reconnection"];
                default:return L["device.verifying_settings"];
            }
    }
 }
 internal sealed partial class Dashboard {
    UsbOperation currentUsb;
    UsbOperation StartUsb(string phase,bool continueJob=false){
        if(!continueJob || currentUsb==null){
            usbStart=clock.ElapsedMilliseconds;
            currentUsb=new UsbOperation(()=>clock.ElapsedMilliseconds,phase);
        }else currentUsb.Stage(phase);
        pulse.Foreground=Brushes.Turquoise;
        Overlay(currentUsb.Title(L),L["device.keep_pedals_connected"]);
        UpdateUsb();
        return currentUsb;
    }
    void UpdateUsb(){
        if(currentUsb==null || problem || conflict)return;
        operation.Text=currentUsb.Title(L);
        elapsed.Text=((clock.ElapsedMilliseconds-usbStart)/1000)+" s";
    }
    readonly UsbOperationManager operations=new UsbOperationManager();
    Task draining=>operations.Completion;
    Task<T> WaitUsb<T>(Task monitors,Func<T> work,UsbOperation job)=>operations.Run(monitors,work,()=>job.Expired,
        ()=>{if(!hidden && shell.IsVisible)UpdateUsb();},()=>L["device.time_limit_reached"]+job.Title(L));
    void EndUsb(){
        currentUsb=null;
        if(!problem && !conflict)DismissOverlay();
    }
 }
}
