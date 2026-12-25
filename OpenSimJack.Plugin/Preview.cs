// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    bool demo,stoppingReaders;
    Pedal[] beforePreview;
    bool Preview => beforePreview!=null;
    bool UsbBlocked => demo || stoppingReaders || Simulating;
    bool CanEnterDemo => !demo && !stoppingReaders && !loaded && !reading && !writing &&
        !problem && !conflict && capture==null && pending==null && currentUsb==null &&
        !end.IsCancellationRequested && !Preview &&
        (!LinkConnected || readIssue=="firmware" || readIssue=="link.unverified");

#if DEBUG
    readonly string simulation=ReadSimulation(Path.Combine(
        Path.GetDirectoryName(typeof(Dashboard).Assembly.Location),"OpenSimJack","Debug.json"));
    bool Simulating => simulation!=null;
    bool LinkConnected => Simulating ? simulation!="disconnected" : online && sensors;

    // A broken configuration must never silently reconnect a physical device.
    static string ReadSimulation(string path){
        try{
            using(var file=File.OpenRead(path)){
                if(file.Length>4096)return "invalid";
                using(var reader=new StreamReader(file)){
                    var parser=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=5};
                    var config=parser.Deserialize<System.Collections.Generic.Dictionary<string,object>>(reader.ReadToEnd());
                    var options=(System.Collections.Generic.IDictionary<string,object>)config["firmwareSimulation"];
                    if(!(bool)options["enabled"])return null;
                    var value=(string)options["version"];
                    if(value=="unknown" || value=="disconnected")return value;
                    Version version;
                    return Version.TryParse(value,out version) && version.Build>=0 && version.Revision<0 &&
                        version.ToString()==value ? value : "invalid";
                }
            }
        }catch(FileNotFoundException){return null;}
         catch(DirectoryNotFoundException){return null;}
         catch(Exception){return "invalid";}
    }
    void Simulate(){
        bool identified=simulation!="disconnected" && simulation!="unknown" && simulation!="invalid";
        Identify(null,identified?simulation:null,false);
        readIssue=simulation=="invalid"?"simulation.invalid":simulation=="unknown"?"link.unverified":
            identified && !ControllerInfo.SupportedFirmware(simulation)?"firmware":null;
        if(identified && readIssue==null)BeginPreview();
        Buttons();
        ShowState();
    }
#else
    bool Simulating => false;
    bool LinkConnected => online && sensors;
#endif

    void SetupPreview(){
        Part<Button>("EnterDemo").Click+=EnterDemo;
        Part<Button>("ExitDemo").Click+=(s,e)=>{
            if(!demo || stoppingReaders || end.IsCancellationRequested)return;
            for(int i=0;i<cards.Length;i++)cards[i].Load(beforePreview[i]);
            beforePreview=null;
            demo=false;
            readIssue=null;
            read.IsEnabled=true;
            lastState=default;
            resume();
            Changed();
        };
    }
    async void EnterDemo(object sender,RoutedEventArgs e){
        if(!CanEnterDemo || !draining.IsCompleted)return;
        stoppingReaders=true;
        revision++;
        sessions.Stop();
        Buttons();
        try{
            // The dispatcher must not expose the editor while HID handles are draining.
            await sessions.Completion;
        }catch(Exception ex){
            Failure("Demo","USB shutdown",ex.GetType().Name);
        }
        if(end.IsCancellationRequested)return;
        lock(gate){
            online=sensors=linkLost=false;
            loaded=false;
        }
        stoppingReaders=false;
        demo=true;
        readIssue=null;
        Identify(null,null,false);
        BeginPreview();
        Changed();
    }
    void BeginPreview(){
        // Leave the USB baseline, pending writes and PC profile untouched.
        beforePreview=cards.Select(c=>c.Model.Copy()).ToArray();
        sticky=false;Notify("");
        for(int i=0;i<cards.Length;i++){
            var card=cards[i];
            card.MonitorOnly(false);
            card.Load(new Pedal{Min=0,Max=i==1?24300:16000,Filter=2});
            card.Tick(null,null,null);
            card.Pending(false);
            card.Calibrate.IsEnabled=card.Save.IsEnabled=false;
        }
        body.ScrollToTop();
        Responsive();
    }
    void PreviewLabels(){
        var banner=Part<Border>("PreviewBanner");
        banner.Visibility=demo || Simulating?Visibility.Visible:Visibility.Collapsed;
        var leave=Part<Button>("ExitDemo");
        leave.Visibility=demo?Visibility.Visible:Visibility.Collapsed;
        leave.Content=L["demo.exit"];
        var enter=Part<Button>("EnterDemo");
        enter.Content=L["demo.enter"];
        enter.Visibility=CanEnterDemo?Visibility.Visible:Visibility.Collapsed;
        enter.IsEnabled=CanEnterDemo && draining.IsCompleted;
        string caption=demo?L["demo.active"]:"";
#if DEBUG
        if(Simulating)caption=L["simulation.title"]+" · "+simulation+(demo?"\n"+caption:"");
#endif
        Part<TextBlock>("PreviewLabel").Text=caption;
        Part<Expander>("InfoSection").IsEnabled=Part<Expander>("Diagnostics").IsEnabled=!UsbBlocked;
        Part<CheckBox>("ShowClutch").IsEnabled=!UsbBlocked;
        if(UsbBlocked){
            Part<Expander>("InfoSection").IsExpanded=Part<Expander>("Diagnostics").IsExpanded=false;
            status.Text="";
            linkInfo.Text=caption;
            read.IsEnabled=false;
            recover.Visibility=Visibility.Collapsed;
            profileBar.IsEnabled=false;
            drop.IsEnabled=false;
            footer.Text=PluginVersion;
            footer.ToolTip=null;
            if(Preview){
                deviceTitle.Text=L["ui.pedals_alt"];
                profileState.Text=L["demo.temporary"];
                profileState.ToolTip=pedalState.ToolTip=null;
                pedalState.Text="";
            }
        }
    }
 }
}
