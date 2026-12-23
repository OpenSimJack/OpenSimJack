// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using OpenSimJack.SDK;
using SimHub.Plugins;

namespace OpenSimJack.Plugin
{
    [PluginName("OpenSimJack")]
    [PluginAuthor("Deivd Arantes")]
    [PluginDescription("SimJack Pedals · Monitor e configuração USB")]
    public sealed class OpenSimJackPlugin : IPlugin, IWPFSettingsV2
    {
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        public PluginManager PluginManager {get; set;}
        public string LeftMenuTitle => "OpenSimJack";
        public ImageSource PictureIcon => Logo();
        EventLog log;
        public void Init(PluginManager manager) {
            try{
                log=new EventLog(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSimJack"));
                if(log.Enabled(Severity.INFO))log.Add(Severity.INFO,"Plugin initialized | "+Dashboard.Versions().Replace(Environment.NewLine," | "));
            }catch(Exception){/* Diagnostics must not prevent loading the plugin. */}
        }
        public void End(PluginManager manager) { lifetime.Cancel(); log?.Add(Severity.INFO,"Plugin stopped"); log?.Dispose(); }

        static SolidColorBrush Ink(string color)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            b.Freeze(); return b;
        }
        static ImageSource Logo()
        {
            var shape=Geometry.Parse("M86,7 L78,20 Q75,18 69,18 H44 Q32,18 28,32 L20,58 L64,43 V56 L21,61 Q23,67 33,67 H57 Q70,67 74,54 L81,30 Q83,25 81,22 L94,10 Q102,17 97,34 L90,58 Q83,82 57,82 H28 Q-3,82 4,56 L12,28 Q19,3 44,3 H72 Q81,3 86,7 Z");
            var icon=new DrawingImage(new GeometryDrawing(Ink("#2DE2C5"),null,shape));
            icon.Freeze();return icon;
        }

        Control panel;
        public Control GetWPFSettingsControl(PluginManager manager)
        {
            if(panel!=null)return panel;
            var token=lifetime.Token;
            ScrollViewer root;
            using(var xml=typeof(OpenSimJackPlugin).Assembly.GetManifestResourceStream("Panel.xaml"))
                root=(ScrollViewer)XamlReader.Load(xml);
            ((Image)root.FindName("Mark")).Source=Logo();
            new Dashboard(root,token,log);
            return panel=new UserControl{Content=root};
        }
    }
}
