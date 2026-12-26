// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    const string InstalledVersion="0.23.0-beta.2";
    ReleaseVersion updateVersion=ReleaseVersion.Parse(InstalledVersion);
    UpdateCache updates=new UpdateCache();
    bool checkingUpdates,updateReady,automatic=true;
    string dismissedTag,updateMessage;
    string UpdatePath(string file)=>Path.Combine(Path.GetDirectoryName(SettingPath),file);
    bool AutoEligible=>updateVersion.Channel!=ReleaseVersion.Stage.Alpha;
#if DEBUG
    internal sealed class UpdateFixture {
        public bool enabled {get;set;}
        public string installed {get;set;}
        public string available {get;set;}
        internal UpdateOffer Read(ReleaseVersion installedVersion){
            if(available=="offline")throw new IOException();
            if(available=="none")return null;
            var v=ReleaseVersion.Parse(available);
            if(v==null)throw new InvalidDataException();
            return UpdateOffer.Create(installedVersion,v.Tag,"OpenSimJack-"+v.Number+".zip");
        }
    }
    UpdateFixture fixture;
    void ReadFixture(){
        var path=Path.Combine(Path.GetDirectoryName(typeof(Dashboard).Assembly.Location),"OpenSimJack","Updates.json");
        try{
            if(!File.Exists(path))return;
            if(new FileInfo(path).Length>4096)throw new InvalidDataException();
            var f=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<UpdateFixture>(File.ReadAllText(path));
            if(!f.enabled)return;
            fixture=f;
            updateVersion=ReleaseVersion.Parse(f.installed)??throw new InvalidDataException();
        }catch(Exception){
            fixture=new UpdateFixture();
            updateMessage="updates.invalid";
        }
    }
    bool MockUpdates=>fixture!=null;
#else
    bool MockUpdates=>false;
#endif
    void SetupUpdates(){
        Part<Button>("SettingsDownload").Click+=(s,e)=>OpenRelease(true);
        Part<Button>("CheckUpdates").Click+=(s,e)=>CheckUpdates(true);
        Part<Button>("DownloadUpdate").Click+=(s,e)=>OpenRelease(true);
        Part<Button>("UpdateNotes").Click+=(s,e)=>OpenRelease(false);
        Part<Button>("DismissUpdate").Click+=(s,e)=>{
            dismissedTag=updates.Offer?.Version.Tag;
            RenderUpdates();
        };
        Part<CheckBox>("AutoUpdates").Click+=(s,e)=>{
            bool value=Part<CheckBox>("AutoUpdates").IsChecked==true;
            try{
                if(!MockUpdates){
                    Directory.CreateDirectory(Path.GetDirectoryName(SettingPath));
                    File.WriteAllText(UpdatePath("updates.settings"),value.ToString());
                }
                automatic=value;
                updateMessage=null;
                if(value)CheckUpdates(false);
            }catch(Exception){updateMessage="updates.save_failed";}
            RenderUpdates();
        };
        Part<Border>("UpdateBanner").SizeChanged+=(s,e)=>AdjustLinkMargin();
    }
    void AdjustLinkMargin(){
        var banner=Part<Border>("UpdateBanner");
        linkScreen.Margin=new Thickness(0,66+(banner.Visibility==Visibility.Visible?banner.ActualHeight+8:0),0,0);
    }
    void OpenUpdates(){
        if(!updateReady){
#if DEBUG
            ReadFixture();
#endif
            if(!MockUpdates){
                try{
                    var path=UpdatePath("updates.settings");
                    automatic=!File.Exists(path) || File.ReadAllText(path).Trim()=="True";
                }catch(Exception){automatic=false;}
                updates=UpdateCache.Load(UpdatePath("updates.cache"),updateVersion);
            }
            updateReady=true;
        }
        RenderUpdates();
        CheckUpdates(false);
    }
    async void CheckUpdates(bool manual){
        if(!updateReady || checkingUpdates || end.IsCancellationRequested || updateMessage=="updates.invalid")return;
        if(!manual && (!automatic || !AutoEligible || !updates.Due(DateTime.UtcNow)))return;
        checkingUpdates=true;
        updateMessage=null;
        RenderUpdates();
        UpdateOffer result=null;
        bool success=false;
        try{
#if DEBUG
            if(MockUpdates)result=fixture.Read(updateVersion);
            else
#endif
            result=await Task.Run(()=>UpdateFeed.Fetch(updateVersion,end),end);
            success=true;
        }catch(Exception){ /* Network failures must not interrupt pedal operation. */ }
        // The host may open the panel without a WPF synchronization context.
        if(end.IsCancellationRequested)return;
        if(shell.Dispatcher.CheckAccess())FinishUpdateCheck(result,success,manual);
        else if(!shell.Dispatcher.HasShutdownStarted)
            _ = shell.Dispatcher.BeginInvoke(new Action(()=>FinishUpdateCheck(result,success,manual)));
    }
    void FinishUpdateCheck(UpdateOffer result,bool success,bool manual){
        checkingUpdates=false;
        if(end.IsCancellationRequested)return;
        updates.Attempt=DateTime.UtcNow;
        if(success){
            updates.Success=updates.Attempt;
            updates.Offer=result;
            if(manual)updateMessage=result==null?"updates.current":"updates.available";
        }else if(manual)updateMessage="updates.failed";
        if(!MockUpdates)updates.Save(UpdatePath("updates.cache"),updateVersion);
        RenderUpdates();
    }
    void OpenRelease(bool download){
        if(updates.Offer==null || shade.Visibility==Visibility.Visible)return;
        string url=download?updates.Offer.Download:updates.Offer.Notes;
#if DEBUG
        if(MockUpdates){
            MessageBox.Show(L["updates.test"]+"\n\n"+url,"OpenSimJack",MessageBoxButton.OK,MessageBoxImage.Information);
            return;
        }
#endif
        try{
            using(var process=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
        }catch(Exception){
            MessageBox.Show(L["updates.browser"]+"\n"+url,"OpenSimJack",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
    void RenderUpdates(){
        if(!updateReady)return;
        var offer=updates.Offer;
        bool show=offer!=null && dismissedTag!=offer.Version.Tag && shade.Visibility!=Visibility.Visible &&
            !writing && capture==null;
        var banner=Part<Border>("UpdateBanner");
        banner.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        AdjustLinkMargin();
        var prefix=MockUpdates?L["updates.test"]+" · ":"";
        string available=offer==null?"":L.Format("updates.available",offer.Version.Number);
        Part<TextBlock>("UpdateTitle").Text=prefix+available;
        Part<Button>("DownloadUpdate").Content=L["updates.download"];
        Part<Button>("UpdateNotes").Content=L["updates.notes"];
        var direct=Part<Button>("SettingsDownload");
        direct.Content=L["updates.download"];
        direct.Visibility=offer!=null?Visibility.Visible:Visibility.Collapsed;
        var close=Part<Button>("DismissUpdate");
        close.ToolTip=L["ui.dismiss_message"];
        AutomationProperties.SetName(close,L["ui.dismiss_message"]);
        Part<Expander>("UpdatesSection").Header=L["updates.title"];
        var toggle=Part<CheckBox>("AutoUpdates");
        toggle.Content=L["updates.auto"];
        toggle.IsChecked=automatic && AutoEligible;
        toggle.IsEnabled=AutoEligible && updateMessage!="updates.invalid";
        var check=Part<Button>("CheckUpdates");
        check.Content=L[checkingUpdates?"updates.checking":"updates.check"];
        check.IsEnabled=!checkingUpdates && updateMessage!="updates.invalid";
        string last=updates.Success==default?L["updates.never"]:updates.Success.ToLocalTime().ToString("g",L.Culture);
        Part<TextBlock>("UpdateDetail").Text=prefix+L.Format("updates.installed",updateVersion.Number)+"\n"+
            L.Format("updates.last",last)+(AutoEligible?"":"\n"+L["updates.alpha"]);
        Part<TextBlock>("UpdateResult").Text=updateMessage=="updates.available"?available:
            updateMessage==null?available:L[updateMessage];
    }
 }
}
