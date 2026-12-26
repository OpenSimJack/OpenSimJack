// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Linq;


using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
    public sealed class AutoRead {
        long since=-1;
        bool tried;
        public void Reset(){since=-1;tried=false;}
        public void Consume(){tried=true;}
        public bool Due(long ms,bool connected,bool busy){
            if(!connected){Reset();return false;}
            if(busy || tried)return false;
            if(since<0)since=ms;
            if(ms-since<500)return false;
            tried=true;return true;
        }
    }
    internal sealed partial class Dashboard {
        readonly AutoRead autoRead=new AutoRead();
        bool reading,showClutch=true;
        int Channels=>showClutch?3:2;
        ControllerInfo controller;
        string currentFirmware;
        TextBlock deviceTitle,deviceDetails,deviceAccess;
        UniformGrid deviceFields;
        void ShowFields(ControllerInfo info,string version){
            deviceFields.Children.Clear();
            deviceFields.Visibility=info==null?Visibility.Collapsed:Visibility.Visible;
            if(info==null)return;
            Action<string,string> field=(label,value)=>{
                var box=new StackPanel{Margin=new Thickness(0,2,12,8)};
                box.Children.Add(new TextBlock{Text=label,Foreground=Brushes.LightSteelBlue,FontSize=12});
                box.Children.Add(new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,FontSize=14,FontWeight=FontWeights.SemiBold});
                deviceFields.Children.Add(box);
            };
            field(L["status.usb_product"],info.Product.Length==0?L["status.unavailable"]:info.Product);
            field("Firmware",version??L["status.unavailable"]);
            field(L["status.usb_serial"],info.MaskedSerial);
            field("VID",info.Vid.ToString("X4"));
            field("PID",info.Pid.ToString("X4"));
            field(L["status.usb_revision"],info.Revision<0?"—":info.Revision.ToString("X4"));
        }
        bool Writable => !UsbBlocked && controller!=null && controller.CanWrite(currentFirmware) &&
            string.Equals(controller.Serial,serial,StringComparison.OrdinalIgnoreCase);
        void Identify(ControllerInfo info,string version,bool valid){
            controller=info;currentFirmware=version;
            var warning=ControllerInfo.FirmwareWarning(version);
            bool passive=info!=null && (!info.CanQuery || warning!=null);
            foreach(var card in cards)card.MonitorOnly(passive);
            profileBar.Visibility=passive?Visibility.Collapsed:Visibility.Visible;
            drop.Visibility=passive?Visibility.Collapsed:Visibility.Visible;
            deviceTitle.Text=L.Text(info?.Title)??L["ui.pedals_alt"];
            ShowFields(info,version);
            deviceDetails.Text=L.Text(info?.Description)??L["ui.waiting_for_usb_identification"];
            bool allowed=valid && info!=null && info.CanWrite(version);
            deviceAccess.Text=info==null?"":allowed?L["status.controller_and_firmware_validated_for_writing"]:
                !info.CanQuery?L["status.monitoring_only_no_command_sent"]:
                warning!=null?L.Firmware(version):
                !valid?L["status.read_settings_before_writing"]:
                !PedalWrite.Valid(info.Serial)?L["status.read_only_usb_serial_unavailable"]:L["status.read_only_firmware_not_validated"];
            deviceAccess.Foreground=allowed?Brushes.Turquoise:Brushes.Orange;
        }
        TextBlock footer,linkInfo;
        const string PluginVersion="OpenSimJack "+InstalledVersion;
        UniformGrid diagnosticCards;
        Pedal[] onDisk;
        void SetupLayout(ScrollViewer root,string path){
            deviceTitle=(TextBlock)root.FindName("DeviceTitle");
            deviceFields=(UniformGrid)root.FindName("DeviceFields");
            deviceDetails=(TextBlock)root.FindName("DeviceDetails");
            deviceAccess=(TextBlock)root.FindName("DeviceAccess");
            footer=(TextBlock)root.FindName("Footer");
            linkInfo=(TextBlock)root.FindName("LinkInfo");
            diagnosticCards=(UniformGrid)root.FindName("DiagnosticCards");
            foreach(var c in cards)diagnosticCards.Children.Add(c.Diagnostics);
            var toggle=(CheckBox)root.FindName("ShowClutch");
            var note=(TextBlock)root.FindName("LayoutNote");
            try{showClutch=!File.Exists(path) || File.ReadAllText(path)!="hidden";}catch(Exception){Failure("Clutch preference","read","File unavailable");showClutch=true;}
            toggle.IsChecked=showClutch;
            SetLayout();
            toggle.Click+=(s,e)=>{
                bool show=toggle.IsChecked==true;
                if(!show && !cards[2].Model.Same(baseline[2])){
                    toggle.IsChecked=true;Notify(L["status.save_or_discard_clutch_edits_before_hiding"],Kind.Warning);return;
                }
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path,show?"visible":"hidden");
                }catch(Exception){Failure("Clutch preference","save","File unavailable");toggle.IsChecked=showClutch;Notify(L["status.could_not_save_preference"],Kind.Error);return;}
                showClutch=show;SetLayout();
                note.Text=L["ui.hiding_the_clutch_keeps_its_saved_settings"];
                if(loaded && !Dirty)MatchUsbProfile();
                Changed();
            };
        }
        void SetLayout(){
            if(shell!=null){Responsive();cards[2].Test(showClutch && diagnosticCards.Visibility==Visibility.Visible);return;}
            columns.Columns=diagnosticCards.Columns=Channels;
            cards[2].View.Visibility=showClutch?Visibility.Visible:Visibility.Collapsed;
            cards[2].Test(showClutch && diagnosticCards.Visibility==Visibility.Visible);
        }
        void ShowState(){
            if(choose==null || baseline==null)return;
            if(Preview){PreviewLabels();return;}
            bool diff=false,edited=false;
            for(int i=0;i<3;i++){
                bool changed=i<Channels && NewSettings(i);
                cards[i].Pending(changed && loaded);
                diff|=changed;
                if(i<Channels && onDisk!=null){
                    var p=cards[i].Model.Copy();
                    var file=onDisk[i].Copy();
                    if(i==1){
                        // A verified write replaces the kg target with the measured ADC limits.
                        edited|=Math.Abs(p.Limit-file.Limit)*Pedal.CountsPerKg>0.500001;
                        p.Target=file.Target=null;
                    }
                    p.Min=file.Min;p.Max=file.Max;

                    edited|=!p.Same(file);
                }
            }
            saveProfile.IsEnabled=active!=null && onDisk!=null && edited;
            profileState.Text=active==null?L["ui.no_profile"]:onDisk==null?L["status.profile_unavailable"]:
                edited?L["status.profile_modified"]:L["status.profile_saved"];
            profileState.Foreground=active==null?Brushes.Silver:onDisk==null || edited?Brushes.Orange:Brushes.MediumSpringGreen;
            profileState.ToolTip=active==null?L["status.select_new_to_create_a_pc_profile"]:onDisk==null?
                L["status.could_not_check_the_pc_profile"]:edited?
                L.Format("status.settings_differ_from_0_use_save_profile",active):
                L.Format("status.settings_match_profile_0_on_this_pc",active);

            if(writing || reading || !loaded || !Writable){
                bool restricted=controller!=null && !Writable;
                pedalState.Text=writing?L["status.checking_usb"]:reading?L["status.reading_pedals"]:restricted?L["status.read_only"]:L["ui.waiting_for_readout"];
                pedalState.Foreground=restricted?Brushes.Orange:Brushes.Silver;
                pedalState.ToolTip=null;
            }else{
                pedalState.Text=diff?L["status.pending_changes"]:L["status.pedals_up_to_date"];
                pedalState.Foreground=diff?Brushes.Orange:Brushes.MediumSpringGreen;
                pedalState.ToolTip=diff?L["status.some_changes_have_not_been_written_to"]:
                    L["status.settings_match_the_pedals"];
            }
        }
        bool LoadReadback(byte[] snapshot,string identity,bool automatic,out bool keep){
            var next=Enumerable.Range(0,3).Select(i=>Pedal.Decode(snapshot,i)).ToArray();
            bool guarded=PedalWrite.Valid(protectedSerial) &&
                string.Equals(protectedSerial,identity,StringComparison.OrdinalIgnoreCase);
            bool returning=guarded || automatic && PedalWrite.Valid(writeReturnSerial) &&
                string.Equals(writeReturnSerial,identity,StringComparison.OrdinalIgnoreCase);
            bool failed=returning && writeFailure!=null;
            bool matches=returning && expectedWrite!=null && expectedWrite.SequenceEqual(snapshot);
            bool diverged=returning && !(expectedWrite??original??new byte[0]).SequenceEqual(snapshot);
            keep=returning && Dirty;
            writeStatus.Text=returning?(writeFailure??""):"";
            writeReturnSerial=null;writeFailure=null;
            if(matches && failed){
                // A late read may validate a write that did not return its acknowledgements.
                for(int i=0;i<3;i++){
                    var p=cards[i].Model.Copy();
                    try{p.Max=p.MaximumForWrite(i);p.Target=null;}catch(InvalidOperationException){continue;}
                    if(p.SameDeviceSettings(next[i]))cards[i].Load(p);
                }
            }
            bool ask=(failed && !matches || diverged) && (keep || expectedWrite!=null);
            baseline=next;
            for(int i=0;i<3;i++){cards[i].UsbMin=next[i].Min;cards[i].UsbMax=next[i].Max;}
            original=snapshot;serial=identity;
            if(ask){
                protectedSerial=identity;
                conflict=true;keep=true;
                Overlay(L["status.settings_differ"],L["status.choose_between_local_edits_and_pedal_settings"],"UseUsb","KeepLocal");
            }else{
                protectedSerial=null;expectedWrite=null;
                if(!keep){
                    Set(next);
                    if(!returning || active==null)MatchUsbProfile();
                }
            }
            return true;
        }
        async Task ReadUsb(bool automatic){
            if(UsbBlocked)return;
            if(reading || writing || capture!=null || pending!=null || end.IsCancellationRequested)return;
            if(!draining.IsCompleted || conflict || problem)return;
            if(!automatic && protectedSerial==null && !CanReplace())return;

            if(UsbBlocked)return;
            int mark=revision;
            autoRead.Consume();reading=true;readIssue=null;
            columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=drop.IsEnabled=false;
            sticky=false;
            bool checking=currentUsb!=null && expectedWrite!=null;
            long readStart=clock.ElapsedMilliseconds;
            var job=StartUsb(checking?"verify":"read",checking);
            var fault=new UsbFault();
            bool succeeded=false;
            string afterWrite=automatic && writeFailure==null?writeReturnSerial:null;
            Notify("");
            report.Text=L["status.reading_settings"];writeStatus.Text="";
            ControllerInfo detected=null;
            Identify(null,null,false);
            byte[] snapshot=null;string identity=null,fw=null;bool checkedVersion=false;
            loaded=false;footer.Text=PluginVersion;footer.ToolTip=null;Buttons();ShowState();
            try{
                var msg=await WaitUsb(Task.CompletedTask,()=>{
                    string result=DirectQuery.Run(()=>job.Expired || end.IsCancellationRequested || Volatile.Read(ref revision)!=mark,b=>snapshot=b,id=>identity=id,v=>{fw=v;checkedVersion=true;job.ReadStep=2;},c=>{detected=c;job.ReadStep=1;},fault);
                    return result;
                },job);
                if(mark!=revision || end.IsCancellationRequested)return;
                Identify(detected,fw,false);
                if(Logging(Severity.INFO))log.Add(Severity.INFO,"USB identification | "+DeviceInfo(detected,fw));
                if(detected!=null && !detected.CanQuery){
                    log?.Add(Severity.WARNING,"Unverified controller");
                    report.Text=L["status.monitoring_only_controller_not_validated"];report.ToolTip=null;Notify(report.Text,Kind.Warning);return;
                }
                if(checkedVersion && !ControllerInfo.SupportedFirmware(fw)){
                    footer.Text=PluginVersion+"    •    Firmware "+(fw??L["status.unavailable"]);
                    if(fw==null)Failure("USB read","firmware","FIRMWARE_UNSUPPORTED",readStart,detected,fw);
                    else if(Logging(Severity.WARNING))log.Add(Severity.WARNING,"FIRMWARE_UNSUPPORTED | "+DeviceInfo(detected,fw));
                    report.Text=L.Firmware(fw);
                    report.ToolTip=null;Notify(report.Text,Kind.Error);
                    return;
                }
                if(snapshot==null){
                    Failure("USB read",job.Phase,fault.ToString(),readStart,detected,fw);
                    report.Text=fault.Code==UsbError.SOFTWARE_CONFLICT?L["status.close_simjack_control_and_click_refresh"]:L["status.read_failed_click_refresh"];
                    readIssue=fault.Code==UsbError.SOFTWARE_CONFLICT?"device.close_the_simulator_and_simjack_control":"link.check";report.ToolTip=L.UsbMessage(fault.Code);return;
                }
                bool keep;
                bool late=writeFailure!=null && expectedWrite!=null && expectedWrite.SequenceEqual(snapshot)
                    && string.Equals(identity,protectedSerial,StringComparison.OrdinalIgnoreCase);
                if(!LoadReadback(snapshot,identity,automatic,out keep)){Notify(report.Text,Kind.Error);return;}
                succeeded=true;
                log?.Add(Severity.INFO,"USB settings read, CRC valid");
                if(conflict)Failure("USB verification","readback","Settings conflict",readStart,detected,fw);
                Identify(detected,fw,true);
                if(Writable)telemetry.Observe(writeAfterConsent && late && !conflict);
                loaded=online && sensors;
                footer.Text=PluginVersion+"    •    Firmware "+(fw??L["status.unavailable"]);
                footer.ToolTip=fw==null?L["status.could_not_verify_version_over_usb"]:L["status.version_read_from_pedals_over_usb"];
                report.Text=keep?L["status.local_edits_kept"]:loaded?"":L["status.waiting_for_pedal_signal"];
                report.ToolTip=null;
                if(!Writable)report.Text=L["status.read_only_see_settings_for_details"];
                if(!PedalWrite.Valid(serial))writeStatus.Text=L["status.device_unidentified_writing_disabled"];
                if(conflict)Notify("");
                else if(!Writable)Notify(report.Text,Kind.Warning);
                else if(late)Notify(L["status.readback_confirmed_settings_no_write_repeated"],Kind.Success);
                else if(afterWrite!=null && string.Equals(afterWrite,identity,StringComparison.OrdinalIgnoreCase))Notify(keep?L["status.write_confirmed_local_edits_kept"]:L["status.settings_written_and_verified"],Kind.Success);
                else Notify(automatic?"":L["status.settings_refreshed"],Kind.Success);
            }catch(Exception ex){
                Failure("USB read",job.Phase,UsbFault.Classify(ex).ToString(),readStart,detected,fw);
                report.Text=ex is TimeoutException?L["status.read_timed_out"]:L["status.unable_to_read_pedals_try_refresh"];
                if(mark==revision)Notify(report.Text,Kind.Error);
            }
            finally{
                RecordReadTime(readStart,clock.ElapsedMilliseconds,succeeded && loaded && mark==revision);
                reading=false;
                lastOperation=checking?(succeeded && !conflict?"Write verified":"Write verification incomplete"):
                    (succeeded?"USB read successful":"USB read failed");
                if(!succeeded && mark==revision && !end.IsCancellationRequested && online && sensors){
                    if(detected!=null && !detected.CanQuery)readIssue="device.unverified_controller";
                    else if(checkedVersion && !ControllerInfo.SupportedFirmware(fw))
                        readIssue=string.IsNullOrWhiteSpace(fw)?"link.unverified":"firmware";
                    else if(readIssue==null)readIssue=checking?"status.verification_unavailable":"link.check";
                    Notify("");
                }
                EndUsb();
                columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=true;
                Changed();
            }
        }
    }
}
