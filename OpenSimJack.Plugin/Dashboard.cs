// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin
{
    public sealed class Draft
    {
        public string Format;
        public Pedal[] Channels;
        public static void Save(string path,Pedal[] settings){
            var channels=settings.Select(p=>p.Copy()).ToArray();
            foreach(var p in channels){p.Min=0;p.Max=0;}
            using(var stream=File.Create(path))
                new DataContractJsonSerializer(typeof(Draft)).WriteObject(stream,new Draft{Format="OpenSimJack-1",Channels=channels});
        }
        public static Pedal[] Open(string path,Pedal[] baseline){
            Draft d;
            using(var stream=File.OpenRead(path)){
                if(stream.Length>65536)throw new InvalidDataException();
                d=(Draft)new DataContractJsonSerializer(typeof(Draft)).ReadObject(stream);
            }
            if(d==null || d.Format!="OpenSimJack-1" || d.Channels==null || d.Channels.Length!=3)throw new InvalidDataException();
            for(int i=0;i<3;i++){
                var p=d.Channels[i];
                ProfileStore.Validate(p,i);
                p.Min=baseline[i].Min;p.Max=baseline[i].Max;
                if(p.Target.HasValue && Math.Abs(p.Target.Value-p.LimitFromAdc())<0.00001)p.Target=null;
            }
            return d.Channels;
        }
    }

    internal sealed partial class Dashboard
    {
        readonly Card[] cards=new Card[3];
        Pedal[] baseline;
        readonly TextBlock status,report,profileState,pedalState;
        readonly Button drop,read,import,export;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        readonly object gate=new object();
        readonly byte[] axes=new byte[7],raw=new byte[64];
        bool online,sensors,loaded,lostDuringRead;
        int revision;
        string reason="Aguardando USB";
        readonly UsbSessionManager sessions=new UsbSessionManager();
        readonly CancellationToken end;
        bool Dirty=>Enumerable.Range(0,3).Any(i=>!cards[i].Model.Same(baseline[i]));
        bool CanReplace()=>!Dirty || Question(L["usb.discard_unapplied_changes"],"OpenSimJack",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
        Button recover;
        int axesSequence;
        UsbError axisError,sensorError;
        string sensorReason="Aguardando USB";
        LinkCheck pending;
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        string writeReturnSerial,writeFailure;
        void AwaitSignal(bool allowRestart){
            StartUsb("connect",true);
            pending=new LinkCheck(clock.ElapsedMilliseconds,allowRestart);
            read.IsEnabled=false;
            status.Text=L["usb.waiting_for_axes_and_sensors"];
            Buttons();
        }
        async void RestartLink(bool automatic){
            if(UsbBlocked || writing || reading || capture!=null || !draining.IsCompleted || end.IsCancellationRequested)return;
            int mark=revision;
            if(!automatic && Question(L["usb.restart_pedal_usb_only_no_settings_will"],
                "OpenSimJack",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(UsbBlocked || mark!=revision || writing || reading || end.IsCancellationRequested || (online && sensors)){
                if(automatic)EndUsb();
                return;
            }
            log?.Add(Severity.WARNING,automatic?"Automatic USB recovery started":"Manual USB recovery started");
            writing=true;loaded=false;pending=null;
            timer.Stop();
            sessions.Stop();
            columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=drop.IsEnabled=false;
            Buttons();
            status.Text=L["usb.restoring_usb"];
            Notify(L["usb.restoring_usb_connection"],Kind.Busy);
            report.Text=L["usb.restarting_pedals_only_no_write"];
            string error=null;
            var job=StartUsb("connect",automatic);
            var identity=serial;
            var fault=new UsbFault();
            var previous=sessions.Completion;
            try{
                error=await WaitUsb(previous,()=>{
                    if(job.Expired)return L["usb.reconnection_timed_out"];
                    return PedalWrite.RecoverOnly(identity,()=>job.Expired || end.IsCancellationRequested || Volatile.Read(ref revision)!=mark,fault);
                },job);
            }catch(Exception ex){error=L.Error(ex.Message);}
            finally{
                lastOperation=error==null?"USB restart requested":"USB restart failed";
                if(error!=null)Failure("USB recovery","restart",fault.ToString(),usbStart);
                writing=false;error=error==null?null:fault.Code==UsbError.NONE?L.Error(error):L.UsbMessage(fault.Code);
                columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=true;
                resume();
                Notify(error??L["usb.usb_restarted_waiting_for_signal"],error==null?Kind.Warning:Kind.Error);
                report.Text=error??L["usb.usb_restarted_waiting_for_signal"];
                if(error==null && sessions.Active)AwaitSignal(false);
                else {EndUsb();if(error!=null)Problem(L["usb.connection_not_confirmed"],error);}
                Changed();
            }
        }
        CheckBox backup;

        Button gear;
        static string SettingPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSimJack","backup.settings");
        void Settings(ScrollViewer root,string path){
            var settings=(Button)root.FindName("Settings");
            var general=(Border)root.FindName("General");
            var note=(TextBlock)root.FindName("Preference");
            backup=(CheckBox)root.FindName("Backup");
            var page=(StackPanel)root.FindName("PedalPage");
            var pedals=(RadioButton)root.FindName("PedalsTab");

            gear=settings;
            Action<bool> switchPage=show=>{
                page.Visibility=show?Visibility.Collapsed:Visibility.Visible;
                general.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                ((StackPanel)root.FindName("Tools")).Visibility=page.Visibility;
                pedals.Visibility=general.Visibility;
                ((ScrollViewer)root.FindName("Body")).ScrollToTop();
                Responsive();
                if(shell==root)UpdateLinkScreen();
            };
            pedals.Checked+=(s,e)=>switchPage(false);

            settings.Click+=(s,e)=>{
                bool show=general.Visibility!=Visibility.Visible;
                pedals.IsChecked=!show;
                switchPage(show);
            };
            Action describe=()=>note.Text=backup.IsChecked==true?
                L["usb.enabled_for_all_pedals_on_this_pc"]:
                L["usb.off_previous_backups_are_kept_writes_are"];
            try{
                backup.IsChecked=File.Exists(path) && File.ReadAllText(path)=="enabled";
                describe();
            }catch(Exception){Failure("Backup preference","read","File unavailable");backup.IsChecked=false;note.Text=L["usb.could_not_read_preference_backup_off_for"];}
            backup.Click+=(s,e)=>{
                bool enable=backup.IsChecked==true;
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path,enable?"enabled":"disabled");
                    describe();
                }catch(Exception){
                    Failure("Backup preference","save","File unavailable");backup.IsChecked=!enable;
                    Notify(L["usb.could_not_save_previous_setting_kept"],Kind.Error);
                }
            };
        }
        TextBlock writeStatus;
        string serial;
        byte[] original;
        bool writing;
        Action resume;
        bool NewSettings(int i){
            var m=cards[i].Model;
            return !m.SameDeviceSettings(baseline[i]);
        }
        Grid linkScreen;
        StackPanel editTools,editPage;
        TextBlock linkTitle,linkHint;
        ProgressBar linkProgress;
        Button retryRead,openDiscord;
        const string DiscordUrl="https://discord.gg/2UTfEWSp27";
        void OpenCommunity(object sender,RoutedEventArgs e){
            if(readIssue!="firmware" || !LinkConnected || loaded)return;
            try{
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(DiscordUrl){UseShellExecute=true});
            }catch(Exception ex) when(ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is System.Security.SecurityException){
                MessageBox.Show(L["firmware.open_failed"]+"\n"+DiscordUrl,"OpenSimJack",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
        bool? editLocked;
        string readIssue;
        void SetupLinkScreen(){
            linkScreen=Part<Grid>("LinkScreen");
            editTools=Part<StackPanel>("Tools");editPage=Part<StackPanel>("PedalPage");
            linkTitle=Part<TextBlock>("LinkTitle");linkHint=Part<TextBlock>("LinkHint");
            linkProgress=Part<ProgressBar>("LinkProgress");retryRead=Part<Button>("RetryRead");
            openDiscord=Part<Button>("OpenDiscord");
            openDiscord.Click+=OpenCommunity;
            SetupPreview();
            retryRead.Click+=async (s,e)=>{
#if DEBUG
                if(Simulating && !demo && readIssue=="link.unverified"){Simulate();return;}
#endif
                if(online && sensors && !loaded && !reading && !writing && draining.IsCompleted)
                    await ReadUsb(true);
            };
            UpdateLinkScreen();
        }
        void UpdateLinkScreen(){
            if(linkScreen==null)return;
            PreviewLabels();
            bool connected=LinkConnected;
            if(!connected)readIssue=null;
            bool locked=!Preview && (!connected || !loaded);
            if(locked && profileMenu!=null){profileMenu.IsOpen=false;profileMenu=null;}
            if(editLocked!=locked){editLocked=locked;editTools.IsEnabled=editPage.IsEnabled=!locked;}
            bool show=locked && editPage.Visibility==Visibility.Visible && shade.Visibility!=Visibility.Visible;
            if(!show && linkScreen.Visibility==Visibility.Collapsed)return;
            linkScreen.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            bool failed=connected && readIssue!=null;
            linkProgress.IsIndeterminate=show && !failed;
            if(!show)return;
            linkProgress.Visibility=failed?Visibility.Collapsed:Visibility.Visible;
            bool firmwareBlocked=failed && readIssue=="firmware";
            bool canRetry=failed && !firmwareBlocked && readIssue!="device.unverified_controller" && readIssue!="simulation.invalid";
            openDiscord.Visibility=firmwareBlocked?Visibility.Visible:Visibility.Collapsed;
            openDiscord.Content=L["firmware.discord"];
            retryRead.Visibility=canRetry?Visibility.Visible:Visibility.Collapsed;
            retryRead.IsEnabled=canRetry && draining.IsCompleted;
            retryRead.Content=L["link.retry"];
            if(!connected){
                linkTitle.Text=L["link.offline"];
                linkHint.Text=L["link.waiting"]+"\n"+L["link.hint"];
            }else if(failed){
                linkTitle.Text=L[firmwareBlocked?"firmware.title":readIssue=="device.unverified_controller"?"link.blocked":"status.read_unavailable"];
                linkHint.Text=firmwareBlocked?L.Firmware(currentFirmware)+"\n\n"+L["firmware.community"]:L[readIssue];
            }else{
                linkTitle.Text=L["link.detecting"];
                linkHint.Text=L["device.keep_pedals_connected"];
            }
        }
        void Buttons(){
            UpdateLinkScreen();
            if(tabs!=null)tabs.IsEnabled=Preview || capture==null && loaded && online && sensors;
            gear.IsEnabled=!reading && !writing && capture==null && pending==null;
            recover.Visibility=!UsbBlocked && (controller==null || controller.CanQuery) && (!online || !sensors) && !writing && pending==null && capture==null && !reading && draining.IsCompleted ? Visibility.Visible:Visibility.Collapsed;
            bool ready=!conflict && !problem && draining.IsCompleted && protectedSerial==null && Writable && loaded && !writing && capture==null && read.IsEnabled && online && sensors && PedalWrite.Valid(serial) && original!=null;

            profileBar.IsEnabled=!UsbBlocked && !writing && capture==null && read.IsEnabled && pending==null;
            applyAll.IsEnabled=ready && Enumerable.Range(0,Channels).Any(NewSettings);
            choose.IsEnabled=loaded;
            import.IsEnabled=loaded && profileBar.IsEnabled;
            for(int i=0;i<3;i++)cards[i].Save.IsEnabled=i<Channels && ready && NewSettings(i);
        }
        Pedal[] ScreenItems(){
            var items=cards.Select(c=>c.Model.Copy()).ToArray();
            if(!showClutch)items[2]=baseline[2].Copy();
            return items;
        }
        async void SavePedal(int index){
            if(UsbBlocked)return;
            bool all=index==-1;
            var write=all?applyAll:cards[index].Save;
            Buttons();
            if(!write.IsEnabled || currentUsb!=null)return;
            int mark=revision;
            var old=original;
            var id=serial;
            var items=ScreenItems();
            var p=all?null:items[index];
            var selectedChannels=all?Enumerable.Range(0,Channels).ToArray():new[]{index};
            bool includeClutch=showClutch;
            Func<string> action=()=>all?(includeClutch?L["usb.three_pedals"]:L["usb.throttle_and_brake"]):names[index];
            StackPanel summary;byte[] planned;
            try{
                if(all){
                    planned=PedalWrite.PlanScreen(old,items);
                }else{
                    p.Max=p.MaximumForWrite(index);p.Target=null;
                    planned=PedalWrite.Plan(old,index,p.Min,p.Max,p);
                }
                summary=Summary(planned,selectedChannels);
            }catch(Exception ex){Failure("USB write","planning",ex.GetType().Name);Notify(L.Error(ex.Message),Kind.Error);return;}
            bool keep=backup.IsChecked==true;
            bool retry=autoRecover.IsChecked==true;
            if(!ConfirmWrite(summary,keep))return;
            if(!object.ReferenceEquals(old,original) || id!=serial)return;
            Buttons();
            if(mark!=revision || !write.IsEnabled)return;
            if(Logging(Severity.INFO))log.Add(Severity.INFO,Channel(index)+" USB write requested");
            writeAfterConsent=telemetry.Consent==true;
            writing=true;expectedWrite=planned;protectedSerial=id;
            sticky=false;Notify(L["usb.writing_and_verifying_settings_keep_the_cable"],Kind.Busy);
            backup.IsEnabled=false;
            loaded=false;
            columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=drop.IsEnabled=false;
            Buttons();
            timer.Stop();
            sessions.Stop();
            ShowState();
            status.Text=L["status.checking_usb"];
            report.Text=L["usb.keep_pedals_connected"];
            writeStatus.Text=keep?L["usb.backup_write_and_readback_in_progress"]:L["usb.writing_and_reading_back"];
            bool attempted=false;
            byte[] result=null;
            int sent=0;
            var job=StartUsb("prepare");
            var fault=new UsbFault();
            var previous=sessions.Completion;
            Func<bool> stop=()=>job.Expired || end.IsCancellationRequested;
            try{
                var outcome=await WaitUsb(previous,()=>{
                    byte[] verified=null;
                    string message=PedalWrite.Apply(id,old,index,p,keep,stop,b=>verified=b,()=>{attempted=true;log?.Add(Severity.WARNING,"Automatic USB restart during write verification");},
                        all?items:null,fromScreen:all,allowRecovery:retry,stage:phase=>{job.Stage(phase);if(Logging(Severity.DEBUG))log.Add(Severity.DEBUG,"USB write stage="+phase+" elapsed_ms="+(clock.ElapsedMilliseconds-usbStart));},onSend:()=>Interlocked.Exchange(ref sent,1),fault:fault);
                    return Tuple.Create(message,verified);
                },job);
                result=outcome.Item2;
                string failure=outcome.Item1;
                if(result==null)Failure(Channel(index)+" USB write",job.Phase,(sent!=0?"WRITE_UNCONFIRMED ":"")+fault.ToString(),usbStart);
                else log?.Add(Severity.INFO,"USB write verified, readback matched and CRC valid");
                failureLabel=result==null?(Func<string>)(()=>action()+" · "+L.WriteError(fault.Code,sent!=0)):null;
                writeStatus.Text=failureLabel?.Invoke()??"";
                if(result!=null)AcceptWrite(result,selectedChannels,items,sent!=0);
            }catch(Exception ex){Failure(Channel(index)+" USB write",job.Phase,UsbFault.Classify(ex).ToString(),usbStart);failureLabel=null;writeStatus.Text=L.Error(ex.Message);}
            finally{
                if(Logging(Severity.DEBUG))log.Add(Severity.DEBUG,"USB write duration_ms="+(clock.ElapsedMilliseconds-usbStart));
                writing=false;
                backup.IsEnabled=true;
                report.Text=result==null?L["usb.read_again_before_continuing"]:L["usb.settings_confirmed"];
                columns.IsEnabled=read.IsEnabled=import.IsEnabled=export.IsEnabled=true;
                Changed();
                resume();
                writeReturnSerial=id;
                lastOperation=result!=null?"Write verified":sent==0?"Write blocked before sending":"Write unconfirmed";
                writeFailure=result==null?writeStatus.Text:null;
                Notify(writeFailure??L["usb.write_verified_waiting_for_pedals_to_reconnect"],result==null?Kind.Error:Kind.Warning);
                if(result!=null && !sessions.Active && !end.IsCancellationRequested)Notify(L["usb.settings_confirmed"],Kind.Success);
                if(result!=null && sessions.Active)AwaitSignal(retry && !attempted);
                else{
                    EndUsb();
                    if(result==null){
                        if(sent==0)expectedWrite=null;
                        Problem(sent==0?L["usb.no_settings_sent"]:L["usb.write_unconfirmed"],
                            writeStatus.Text+L["usb.local_edits_were_kept"]);
                    }
                }
            }
        }
        void AcceptWrite(byte[] result,int[] channels,Pedal[] items,bool sent){
            // The SDK verified the readback. Count the first write independently of UI refresh and channel count.
            if(sent && writeAfterConsent && !UsbBlocked)telemetry.Observe(true);
            original=result;
            foreach(int i in channels){
                baseline[i]=Pedal.Decode(result,i);
                var model=baseline[i].Copy();model.Inverted=items[i].Inverted;
                cards[i].UsbMin=model.Min;cards[i].UsbMax=model.Max;
                cards[i].Load(model);
            }
        }
        void Changed(){
            Buttons();
            drop.IsEnabled=!UsbBlocked && Dirty;
            ShowState();
        }
        void Set(Pedal[] models){
            for(int i=0;i<3;i++)cards[i].Load(models[i]);
            Changed();
        }
        bool lostCapture;
        Calibration capture;
        int selected,sequence,lastSample;
        Border strip;
        TextBlock instruction,bounds;
        Button next;
        UniformGrid columns;
        string[] names=>new[]{L["label.throttle"],L["label.brake"],L["label.clutch"]};
        public Dashboard(ScrollViewer root,CancellationToken lifetime):this(root,lifetime,null){}
        public Dashboard(ScrollViewer root,CancellationToken lifetime,EventLog events):this(root,lifetime,events,null){}
        public Dashboard(ScrollViewer root,CancellationToken lifetime,EventLog events,Func<CancellationToken,bool,Task> monitor)
        {
            log=events;
            end=lifetime;
            status=(TextBlock)root.FindName("Status");report=(TextBlock)root.FindName("Report");profileState=(TextBlock)root.FindName("ProfileState");
            pedalState=(TextBlock)root.FindName("PedalState");
            read=(Button)root.FindName("Read");drop=(Button)root.FindName("Drop");
            import=(Button)root.FindName("Import");export=(Button)root.FindName("Export");
            var grid=(UniformGrid)root.FindName("Columns");
            for(int i=0;i<3;i++){cards[i]=new Card(i,Changed,L);grid.Children.Add(cards[i].View);}
            columns=grid;

            Settings(root,SettingPath);
            writeStatus=(TextBlock)root.FindName("WriteStatus");
            recover=(Button)root.FindName("Recover");
            recover.Click+=(s,e)=>RestartLink(false);


            strip=(Border)root.FindName("Session");
            instruction=(TextBlock)root.FindName("Instruction");
            bounds=(TextBlock)root.FindName("Bounds");
            next=(Button)root.FindName("Next");
            next.Click+=(s,e)=>Advance();
            ((Button)root.FindName("Abort")).Click+=(s,e)=>Finish(false,"Captura cancelada. Ajustes anteriores mantidos.");
            for(int i=0;i<3;i++){
                int index=i;
                cards[i].Save.Click+=(s,e)=>SavePedal(index);
                cards[i].Calibrate.Click+=(s,e)=>Begin(index);
            }
            baseline=cards.Select(c=>c.Model.Copy()).ToArray();
            SetupProfiles(root);
            drop.Click+=(s,e)=>{if(UsbBlocked)return;Set(baseline);if(original!=null)MatchUsbProfile();else SelectProfile(null);};
            SetupLayout(root,Path.Combine(Path.GetDirectoryName(SettingPath),"clutch.settings"));
            SetupExtras(root);SetupOverlay();SetupLinkScreen();SetupLogs();SetupLanguage();SetupUpdates();SetupPrivacy(monitor!=null);
            read.Click+=async (s,e)=>await ReadUsb(false);
            var test=(Button)root.FindName("Test");
            var reset=(Button)root.FindName("ResetTest");
            var hint=(TextBlock)root.FindName("Hint");
            bool testing=false;
            test.Click+=(s,e)=>{
                testing=!testing;
                diagnosticCards.Visibility=reset.Visibility=hint.Visibility=testing?Visibility.Visible:Visibility.Collapsed;
                test.Content=testing?L["usb.end_test"]:L["ui.start_test"];
                for(int i=0;i<3;i++)cards[i].Test(testing && i<Channels);
            };
            reset.Click+=(s,e)=>{for(int i=0;i<3;i++)cards[i].Test(testing && i<Channels);};
            timer.Tick+=(s,e)=>Refresh();

            resume=()=>{
                if(demo || stoppingReaders)return;
                sessions.Stop();
                if(pending!=null){pending=null;read.IsEnabled=true;currentUsb=null;}
                ResetLinkLog();
                autoRead.Reset();
                footer.Text=PluginVersion;footer.ToolTip=null;Identify(null,null,false);
                timer.Stop();revision++;
                lock(gate){
                    if(capture!=null)protectedSerial=serial;
                    Finish(false,L["usb.panel_closed_capture_cancelled"]);
                }
                if(!problem && (conflict || pending==null && !writing && !reading))DismissOverlay();

                loaded=false;
                foreach(var card in cards)card.Calibrate.IsEnabled=false;
                for(int i=0;i<3;i++)cards[i].Test(testing && i<Channels);
                lock(gate){linkLost=false;online=false;sensors=false;axisError=sensorError=UsbError.NONE;reason=sensorReason="Aguardando USB";}
                Buttons();ShowState();
                if(writing || !activated || end.IsCancellationRequested)return;
                timer.Start();
#if DEBUG
                if(Simulating){Simulate();return;}
#endif
                sessions.Start(end,draining,monitor??Watch);
            };
            root.IsVisibleChanged+=(s,e)=>SyncVisibility();
            root.Loaded+=(s,e)=>{
                DetachWindow();
                hostWindow=Window.GetWindow(root);
                if(hostWindow!=null)hostWindow.StateChanged+=WindowChanged;
                SyncVisibility();
            };
            root.Unloaded+=(s,e)=>{DetachWindow();VisibilityChanged(false);};
            end.Register(()=>{
                if(!root.Dispatcher.HasShutdownStarted)
                    root.Dispatcher.BeginInvoke(new Action(()=>{timer.Stop();sessions.Stop();DetachWindow();}));
            });
        }
        Window hostWindow;
        bool activated,hidden,linkLost;
        void WindowChanged(object sender,EventArgs e)=>SyncVisibility();
        void DetachWindow(){
            if(hostWindow!=null)hostWindow.StateChanged-=WindowChanged;
            hostWindow=null;
        }
        void SyncVisibility(){
            var owner=hostWindow??Window.GetWindow(shell);
            VisibilityChanged(shell.IsLoaded && shell.IsVisible && owner?.WindowState!=WindowState.Minimized);
        }
        void VisibilityChanged(bool visible){
            if(end.IsCancellationRequested)return;
            hidden=!visible;
            // Only the dispatcher cadence changes. HID readers retain their sample rate.
            timer.Interval=TimeSpan.FromMilliseconds(visible?40:200);
            if(visible){
                if(!PrivacyReady())return;
                telemetry.Open();
                OpenUpdates();
            }
            if(writing){if(visible)UpdateUsb();return;}
            if(!visible){
                lock(gate){
                    if(capture!=null)Finish(false,L["usb.panel_closed_capture_cancelled"]);
                }
                return;
            }
            if(!activated){
                activated=true;
                resume();
            }
            Refresh();
        }
        Task Watch(CancellationToken token,bool sensor)=>Task.Run(()=>Joystick.Monitor(token,b=>{
            lock(gate){
                if(token.IsCancellationRequested)return;
                if(sensor){
                    Buffer.BlockCopy(b,0,raw,0,64);sensors=true;sequence++;
                    if(capture!=null && clock.ElapsedMilliseconds-captureStart<Calibration.DurationMs){
                        capture.Sample(BitConverter.ToInt16(raw,11-2*selected));lastSample=sequence;
                    }
                }
                else{Buffer.BlockCopy(b,0,axes,0,7);online=true;axesSequence++;}
            }
        },null,sensor,(code,msg)=>{
            lock(gate){
                if(token.IsCancellationRequested)return;
                // Keep an edge even if the dispatcher was suspended while minimized.
                if(online && sensors)linkLost=true;
                if(capture!=null)lostCapture=true;
                if(sensor){sensors=false;sensorError=code;sensorReason=msg;}else{online=false;axisError=code;reason=msg;}
            }
        }));
        (bool,bool,bool,string,string,string,bool,bool,bool,bool,bool,bool,bool,string,string,bool,Visibility,Visibility,int,int,int,int,int) lastState;
        void Refresh(){
            if(end.IsCancellationRequested){timer.Stop();return;}
            if(!hidden){
                CheckLanguage();
                if(clock.ElapsedMilliseconds>=nextStatus)RefreshLogStatus();
            }
            if(UsbBlocked)return;
            lock(gate){
                if(capture!=null && (lostCapture || !sensors || !online)){
                    protectedSerial=serial;loaded=false;autoRead.Reset();
                    Finish(false,L["usb.signal_lost_capture_cancelled"]);
                }
                if(linkLost){
                    linkLost=false;
                    autoRead.Reset();
                    if(conflict)DismissOverlay();
                    if(online && sensors){
                        // Both streams returned between UI ticks. Invalidate the stale baseline.
                        loaded=false;revision++;
                        Identify(null,null,false);
                        footer.Text=PluginVersion;footer.ToolTip=null;
                        ShowState();Buttons();
                    }
                }
                if(conflict && (!online || !sensors))DismissOverlay();
                if(!hidden && problem)Part<Button>("Reconnect").IsEnabled=draining.IsCompleted;
                if(capture!=null && sequence==lastSample)DisplayCapture();
                ObserveLink(clock.ElapsedMilliseconds);
                if(pending!=null){
                    if(!hidden)UpdateUsb();
                    var action=currentUsb!=null && currentUsb.Expired?LinkAction.Missing:
                        pending.Check(clock.ElapsedMilliseconds,online,sensors,axesSequence,sequence);
                    if(action!=LinkAction.Wait){
                        if(Logging(Severity.DEBUG))log.Add(Severity.DEBUG,"Reconnect stage="+action+" elapsed_ms="+(clock.ElapsedMilliseconds-usbStart));
                        pending=null;read.IsEnabled=true;
                        if(action==LinkAction.Restart && (online || axisError==UsbError.USB_TIMEOUT) && (sensors || sensorError==UsbError.USB_TIMEOUT)){
                            RestartLink(true);
                            return;
                        }
                        if(action==LinkAction.Connected){
                            loaded=false;report.Text=L["usb.checking_reconnected_pedals"];
                            _=ReadUsb(true);
                            return;
                        }else{
                            EndUsb();
                            Failure("USB recovery","reconnect","Signal not confirmed",usbStart);
                            autoRead.Reset();Notify("");
                        }
                    }
                }
                bool connected=online && sensors;
                if(!connected && (loaded || controller!=null && pending==null || reading && !lostDuringRead)){
                    if(reading)lostDuringRead=true;
                    loaded=false;revision++;footer.Text=PluginVersion;footer.ToolTip=null;Identify(null,null,false);
                    Notify("");ShowState();
                }
                if(!reading)lostDuringRead=false;
                if(autoRead.Due(clock.ElapsedMilliseconds,connected,reading || writing || loaded || pending!=null || capture!=null || conflict || problem || !draining.IsCompleted || !sessions.Active)){
                    _=ReadUsb(true);
                }
                if(hidden)return;
                var state=(online,sensors,loaded,reason,sensorReason,L.Code,pending!=null,
                    draining.IsCompleted,reading,writing,capture!=null,problem,conflict,readIssue,currentFirmware,
                    read.IsEnabled,shade.Visibility,editPage.Visibility,Channels,revision,
                    cards[0].ModelRevision,cards[1].ModelRevision,cards[2].ModelRevision);
                if(!lastState.Equals(state)){
                    lastState=state;
                    status.Text="●  "+L.Text(connected?(pending==null?"Conectado":"Confirmando sinal"):online||sensors?"Sinal parcial":axisError==UsbError.USB_DISCONNECTED?"Desconectado":"Aguardando sinal");
                    linkInfo.Text=L["usb.axes_mi_00"]+(online?"OK":L.Text(reason))+L["usb.sensors_mi_01"]+(sensors?"OK":L.Text(sensorReason))+(loaded?L["usb.settings_0x0206_valid_crc"]:"");
                    Buttons();
                    status.Foreground=online&&sensors?Brushes.Turquoise:Brushes.Silver;
                    for(int i=0;i<3;i++)cards[i].Calibrate.IsEnabled=sensors && loaded;
                }
                for(int i=0;i<3;i++){
                    bool use=sensors;
                    int offset=25-6*i;
                    int zero=BitConverter.ToInt16(raw,offset);
                    bool valid=BitConverter.ToInt16(raw,offset+2)>zero && raw[offset+4]==1;

                    if(capture!=null && selected==i && !capture.Frozen && sequence!=lastSample){
                        lastSample=sequence;
                        if(clock.ElapsedMilliseconds-captureStart<Calibration.DurationMs)capture.Sample(BitConverter.ToInt16(raw,11-2*i));
                        DisplayCapture();
                    }
                    cards[i].Tick(online?(double?)Joystick.Percent(axes,i):null,
                        use?(int?)BitConverter.ToInt16(raw,11-2*i):null,use && valid?(int?)zero:null);
                }
            }
        }
    }
}
