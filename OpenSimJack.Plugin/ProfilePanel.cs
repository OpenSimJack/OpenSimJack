// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;
using System.IO;
using Microsoft.Win32;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
    internal sealed partial class Dashboard {
        readonly ProfileStore profiles=new ProfileStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSimJack","Profiles"));
        Border profileBar;
        Button choose,applyAll,more,saveProfile;
        string active;
        Pedal[] Snapshot(){
            var items=cards.Select(c=>c.Model.Copy()).ToArray();
            var brake=items[1];
            if(!brake.Target.HasValue && brake.Limit>=1 && brake.Limit<=200)brake.Target=brake.Limit;
            return items;
        }
        void SelectProfile(string name){
            active=name;
            onDisk=null;
            if(name!=null){try{onDisk=profiles.Load(name,baseline);}catch(Exception ex){Failure("Local profile","load",ex.GetType().Name);onDisk=null;}}
            ShowState();
            choose.Content=(name==null?L["profile.load_profile"]:name.Length>16?name.Substring(0,15)+"…":name)+"  ▾";
            choose.ToolTip=name??L["profile.choose_a_pc_profile"];
            more.IsEnabled=name!=null;
        }
        void MatchUsbProfile(){
            string[] matches;
            try{matches=profiles.Matches(baseline,Channels);}
            catch(Exception ex){
                Failure("Local profile","scan",ex.GetType().Name);
                SelectProfile(null);
                choose.ToolTip=L["profile.could_not_check_pc_profiles"];
                return;
            }
            var current=matches.FirstOrDefault(n=>string.Equals(n,active,StringComparison.OrdinalIgnoreCase));
            SelectProfile(current??(matches.Length==1?matches[0]:null));
            if(active==null){
                choose.Content=matches.Length==0?L["profile.no_profile"]:L["profile.matching_profiles"];
                choose.ToolTip=matches.Length==0?L["profile.no_matching_profile_click_to_load_one"]:
                    L["profile.multiple_profiles_match_choose_from_the_list"]+string.Join("\n",matches);
            }
        }
        string AskName(string initial){
            var box=new TextBox{Text=initial,MaxLength=60,Margin=new Thickness(0,12,0,14),Height=31};
            var win=new Window{Title=L["profile.opensimjack_profile"],SizeToContent=SizeToContent.Height,Width=370,
                Owner=Window.GetWindow(choose),WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                Background=new SolidColorBrush(Color.FromRgb(24,31,38)),ShowInTaskbar=false};
            var panel=new StackPanel{Margin=new Thickness(18)};
            panel.Children.Add(new TextBlock{Text=L["profile.profile_name"],Foreground=Brushes.White,FontSize=16});panel.Children.Add(box);
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var ok=new Button{Content=L["label.confirm"],IsDefault=true,Padding=new Thickness(12,5,12,5)};
            ok.Click+=(s,e)=>{if(!string.IsNullOrWhiteSpace(box.Text))win.DialogResult=true;};
            row.Children.Add(new Button{Content=L["ui.cancel"],IsCancel=true,Padding=ok.Padding,Margin=new Thickness(0,0,8,0)});
            row.Children.Add(ok);panel.Children.Add(row);win.Content=panel;
            win.Loaded+=(s,e)=>{box.Focus();box.SelectAll();};
            return win.ShowDialog()==true?box.Text.Trim():null;
        }
        ContextMenu profileMenu;
        bool CanEditProfile=>!UsbBlocked && loaded && online && sensors && profileBar.IsEnabled;
        void Safe(Action run){
            if(!CanEditProfile)return;
            try{run();}catch(Exception ex){
                Failure("Local profile","file operation",ex.GetType().Name);
                Notify(ex is IOException && !(ex is InvalidDataException)?L["profile.check_the_name_existing_profiles_and_folder"]:L.Error(ex.Message),Kind.Error);
            }
        }
        void SaveLocal(bool create){
            int mark=revision;
            if(!create && (active==null || !saveProfile.IsEnabled))return;
            string name=create || active==null?AskName(""):active;
            if(name==null)return;
            if(!create && active!=null && Question(L.Format("profile.update_local_profile_0_with_current_settings",name),"OpenSimJack",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(!CanEditProfile || mark!=revision)return;
            var local=Snapshot();
            if(!showClutch && !create && active!=null)local[2]=profiles.Load(name,baseline)[2];
            profiles.Save(name,local,!create && active!=null);
                log?.Add(Severity.INFO,create?"Local profile created":"Local profile updated");
            SelectProfile(name);
            Notify(L["profile.profile_saved_on_pc_no_usb_command"],Kind.Success);
        }
        void SetupProfiles(ScrollViewer root){
            profileBar=(Border)root.FindName("Profiles");
            choose=(Button)root.FindName("Choose");
            more=(Button)root.FindName("More");
            saveProfile=(Button)root.FindName("SaveProfile");
            applyAll=(Button)root.FindName("ApplyAll");
            SelectProfile(null);
            applyAll.Click+=(s,e)=>SavePedal(-1);
            ((Button)root.FindName("NewProfile")).Click+=(s,e)=>Safe(()=>SaveLocal(true));
            saveProfile.Click+=(s,e)=>Safe(()=>SaveLocal(false));
            choose.Click+=(s,e)=>Safe(()=>{
                var menu=new ContextMenu{PlacementTarget=choose,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
                foreach(string name in profiles.List()){
                    var item=new MenuItem{Header=name,IsChecked=string.Equals(active,name,StringComparison.OrdinalIgnoreCase)};
                    item.Click+=(sender,args)=>Safe(()=>{
                        int mark=revision;
                var saved=profiles.Load(name,baseline);
                        if(!CanReplace() || mark!=revision || !CanEditProfile)return;
                        if(!showClutch)saved[2]=baseline[2].Copy();
                        Set(saved);SelectProfile(name);
                        Notify(L["profile.profile_loaded_for_review_usb_unchanged"],Kind.Success);
                    });
                    menu.Items.Add(item);
                }
                if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header=L["profile.select_new_or_import_to_begin"],IsEnabled=false});
                profileMenu=menu;menu.IsOpen=true;
            });
            more.Click+=(s,e)=>{
                var menu=new ContextMenu{PlacementTarget=more,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
                var rename=new MenuItem{Header=L["profile.rename_profile"]};
                var remove=new MenuItem{Header=L["profile.delete_profile"]};
                rename.Click+=(x,y)=>Safe(()=>{
                    int mark=revision;
                string name=AskName(active);
                    if(name==null || name==active || mark!=revision || !CanEditProfile)return;
                    profiles.Rename(active,name);
                log?.Add(Severity.INFO,"Local profile renamed");SelectProfile(name);Notify(L["profile.profile_renamed"],Kind.Success);
                });
                remove.Click+=(x,y)=>Safe(()=>{
                    int mark=revision;
                if(Question(L.Format("profile.delete_local_profile_0_current_settings_will",active),"OpenSimJack",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    if(mark!=revision || !CanEditProfile)return;
                    profiles.Delete(active);
                log?.Add(Severity.INFO,"Local profile deleted");SelectProfile(null);Notify(L["profile.profile_deleted_from_pc"],Kind.Success);
                });
                menu.Items.Add(rename);menu.Items.Add(remove);profileMenu=menu;menu.IsOpen=true;
            };
            import.Click+=(s,e)=>Safe(()=>{
                int mark=revision;
                var dlg=new OpenFileDialog{Filter="OpenSimJack / SimJack Control|*.json"};
                if(dlg.ShowDialog()!=true || mark!=revision || !CanEditProfile)return;
                string name=Path.GetFileNameWithoutExtension(dlg.FileName);
                if(name.EndsWith(".osj",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
                Pedal[] settings;
                try{settings=Draft.Open(dlg.FileName,baseline);}
                catch(System.Runtime.Serialization.SerializationException){throw new InvalidDataException(L["profile.invalid_json"]);}
                catch(InvalidDataException){
                    var sj=SimJackProfile.Read(dlg.FileName);
                    double? kg;settings=sj.ConvertTo(baseline,out kg);
                    if(!string.IsNullOrWhiteSpace(sj.profileName))name=sj.profileName;
                    if(kg.HasValue){
                        var response=Question(L.Format("profile.use_the_estimated_profile_load_of_0",cards[1].FormatLoad(kg.Value)),
                            L["profile.opensimjack_import"],MessageBoxButton.YesNoCancel);
                        if(response==MessageBoxResult.Cancel || mark!=revision || !CanEditProfile)return;
                        if(response==MessageBoxResult.Yes)settings[1].Target=kg;
                    }
                }
                name=AskName(name);
                if(name==null || !CanReplace() || mark!=revision || !CanEditProfile)return;
                profiles.Save(name,settings,false);
                log?.Add(Severity.INFO,"Local profile imported");if(!showClutch)settings[2]=baseline[2].Copy();Set(settings);SelectProfile(name);
                Notify(L["profile.profile_imported_and_saved_on_pc_usb"],Kind.Success);
            });
            export.Click+=(s,e)=>Safe(()=>{
                int mark=revision;
                var dlg=new SaveFileDialog{FileName=active??L["label.settings"],DefaultExt=".json",Filter="OpenSimJack|*.osj.json|SimJack Control v1 ("+L["label.includes_usb_calibration"]+")|*.json",AddExtension=true};
                if(dlg.ShowDialog()!=true || mark!=revision || !CanEditProfile)return;
                if(dlg.FilterIndex==2){
                    if(!loaded)throw new InvalidDataException(L["profile.read_usb_settings_before_exporting_to_simjack"]);
                    SimJackProfile.Export(dlg.FileName,active??Path.GetFileNameWithoutExtension(dlg.FileName),Snapshot(),baseline);
                }else Draft.Save(dlg.FileName,Snapshot());
                log?.Add(Severity.INFO,"Local profile exported");
                Notify(L["profile.current_settings_exported"],Kind.Success);
            });
        }
    }
}
