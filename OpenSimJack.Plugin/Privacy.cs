// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace OpenSimJack.Plugin {
 internal sealed partial class Dashboard {
    Telemetry telemetry;
    bool awaitingConsent,writeAfterConsent;
    void SetupPrivacy(bool mock){
#if !DEBUG
        Part<Border>("ConsentCard").VerticalAlignment=VerticalAlignment.Center;
#endif
        // Mock dashboards never touch a user's preferences or the public service.
        telemetry=new Telemetry(mock?null:Path.Combine(Path.GetDirectoryName(SettingPath),Telemetry.FileName),end);
        telemetry.Changed+=()=>{
            if(!end.IsCancellationRequested && !shell.Dispatcher.HasShutdownStarted)
                shell.Dispatcher.BeginInvoke(new Action(RenderPrivacy));
        };
        Part<Button>("PrivacyYes").Click+=(s,e)=>ChoosePrivacy(true);
        Part<Button>("PrivacyNo").Click+=(s,e)=>ChoosePrivacy(false);
        Part<CheckBox>("PrivacyEnabled").Click+=(s,e)=>ChoosePrivacy(Part<CheckBox>("PrivacyEnabled").IsChecked==true);
        Part<Button>("PrivacyMore").Click+=(s,e)=>{
            var details=Part<TextBlock>("PrivacyDetails");
            details.Visibility=details.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        };
        RenderPrivacy();
    }
    bool PrivacyReady(){
        if(telemetry.Consent.HasValue)return true;
        awaitingConsent=true;
        Part<Grid>("MainContent").IsEnabled=false;
        Part<Grid>("PrivacyPrompt").Visibility=Visibility.Visible;
        RenderPrivacy();
        return false;
    }
    void ChoosePrivacy(bool allow){
        if(end.IsCancellationRequested)return;
        if(!allow)writeAfterConsent=false;
        telemetry.Choose(allow);
        RenderPrivacy();
        if(awaitingConsent){
            awaitingConsent=false;
            Part<Grid>("PrivacyPrompt").Visibility=Visibility.Collapsed;
            Part<Grid>("MainContent").IsEnabled=true;
            if(!hidden)VisibilityChanged(true);
        }else if(allow && activated && loaded && Writable && online && sensors){
            telemetry.Observe(false);
        }
    }
    void RenderPrivacy(){
        if(telemetry==null)return;
        Part<Expander>("PrivacySection").Header=L["privacy.title"];
        Part<TextBlock>("PrivacyHeading").Text=L["privacy.help"];
        Part<TextBlock>("PrivacyIntro").Text=L["privacy.intro"];
        Part<TextBlock>("PrivacyData").Text=L["privacy.data"];
        Part<TextBlock>("PrivacyNote").Text=L["privacy.note"];
        Part<Button>("PrivacyYes").Content=L["privacy.allow"];
        Part<Button>("PrivacyNo").Content=L["privacy.deny"];
        var toggle=Part<CheckBox>("PrivacyEnabled");
        toggle.Content=L["privacy.share"];
        toggle.IsChecked=telemetry.Consent==true;
        Part<Button>("PrivacyMore").Content=L["privacy.more"];
        Part<TextBlock>("PrivacyDetails").Text=L["privacy.intro"]+"\n\n"+L["privacy.data"]+"\n\n"+L["privacy.note"];
        var last=telemetry.Last;
        Part<TextBlock>("PrivacyLast").Text=L.Format("privacy.last",last==default?L["updates.never"]:last.ToLocalTime().ToString("g",L.Culture));
        Part<TextBlock>("PrivacyError").Text=telemetry.StorageError?L["privacy.error"]:"";
    }
 }
}
