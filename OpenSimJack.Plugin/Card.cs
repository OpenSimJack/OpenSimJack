// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin
{
    internal class Card
    {
        static Brush ColorOf(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        static readonly Brush Mint=ColorOf("#2DE2C5"), Muted=ColorOf("#B4C3CE");
        CultureInfo Pt=>L.Culture;
        static TextBlock T(string s,int size=14,Brush b=null)=>new TextBlock{Text=s,FontSize=size,Foreground=b??Brushes.WhiteSmoke,VerticalAlignment=VerticalAlignment.Center};
        static Button B(string s)=>new Button{Content=s,Padding=s.Length<=1?new Thickness(7,4,7,4):new Thickness(10,5,10,5),MinWidth=26};
        static DockPanel Pair(UIElement left,UIElement right,int pad=8){
            var row=new DockPanel{Margin=new Thickness(0,pad,0,0)};
            DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);row.Children.Add(left);return row;
        }
        static TextBox Number(int width)=>new TextBox{Width=width,MaxLength=6};
        static void BindBox(TextBox box,Action<double> set,Action refresh){
            box.LostFocus+=(s,e)=>{
                double v;
                if(double.TryParse(box.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v))set(v);
                refresh();
            };
            box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));e.Handled=true;}};
            box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
        }
        DockPanel Step(TextBox field,Func<double> get,Action<double> set){
            var minus=B("−");var plus=B("+");
            minus.Click+=(s,e)=>set(get()-1);plus.Click+=(s,e)=>set(get()+1);
            BindBox(field,set,Show);
            var p=new DockPanel();
            p.Children.Add(minus);DockPanel.SetDock(plus,Dock.Right);p.Children.Add(plus);if(field!=mass){field.MinWidth=35;field.Width=double.NaN;}p.Children.Add(field);return p;
        }
        readonly TextBlock output=T("—",30),kg=T("— kg",19,Mint),preview=T("Saída prevista   —",13,Mint),liveInput=T("Entrada   —",13,Muted),level=T("2"),input=T("50%");
        readonly TextBox bottom=Number(42),top=Number(42),mass=Number(52),point=Number(43);
        readonly Slider filter=new Slider{Minimum=0,Maximum=5,TickFrequency=1,IsSnapToTickEnabled=true};
        readonly Slider force=new Slider{Minimum=1,Maximum=200,TickFrequency=0.1,IsSnapToTickEnabled=true};
        readonly Button[] icons=new Button[5];
        readonly TextBlock unit=T("kg",12,Mint);
        readonly DockPanel chart=new DockPanel();
        double factor=1;
        public void Units(bool pounds){
            rendered=false;
            factor=pounds?1/0.45359237:1;
            unit.Text=pounds?"lb":"kg"; Show();
        }
        public string FormatLoad(double v)=>(v*factor).ToString("F1",Pt)+" "+unit.Text;
        public void Fit(bool compact){
            chart.Height=compact?177:224;
            View.Padding=new Thickness(compact?10:13);
        }
        void SetZone(bool lower,double v){
            int x=(int)Math.Max(0,Math.Min(99-(lower?Model.Top:Model.Bottom),Math.Round(v)));
            if(lower)Model.Bottom=x;
            else if(Model.Top!=x){
                // USB snapshots only carry ADC limits. Preserve the useful endpoint before changing Top.
                double kgBefore=Model.Limit;
                Model.Top=x;
                if(index==1 && Model.Max>Model.Min){
                    Model.Target=Math.Abs(kgBefore-Model.LimitFromAdc())<0.000001?(double?)null:kgBefore;
                }
            }
            Update();
        }
        readonly Travel travel=new Travel();
        readonly StackPanel details=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,0)};
        readonly TextBlock step=T("Aguardando sinal",14,Mint),adc=T("",13,Muted),range=T("",13,Muted),limits=T("",13,Muted);
        readonly string[] stages={"Vá até um extremo","Chegue a 98%","Volte a 2% ou menos","Volte a 2% ou menos","Chegue a 98%","Curso completo"};
        public void Test(bool show){
            rendered=false;
            travel.Reset();
            details.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            step.Text=L["card.waiting_for_signal"];adc.Text=range.Text=limits.Text="";
        }
        void Observe(double? actual,int? raw){
            if(details.Visibility!=Visibility.Visible)return;
            travel.Sample(actual,raw);
            step.Text=!actual.HasValue?L["card.no_usb_signal"]:travel.Stage==5?L.Text(stages[5]):
                travel.Peak-travel.Bottom>=5?L["card.motion"]+L.Text(stages[travel.Stage]):L.Text(stages[travel.Stage]);
            range.Text=actual.HasValue?string.Format(Pt,L["card.usb_output_0_f1_to_1_f1"],travel.Bottom,travel.Peak):L["card.usb_output"];
            adc.Text=raw.HasValue?"ADC   "+raw+"   ·   "+travel.Low+L["card.to"]+travel.High:"ADC   —";
            limits.Text=UsbMax>UsbMin?L["card.usb_calibration"]+UsbMin+L["card.to"]+UsbMax:L["card.calibration"];
        }
        readonly Plot plot=new Plot();
        readonly CheckBox invert=new CheckBox{Content="Inverter prévia",ToolTip="Somente na prévia local.",Foreground=Brushes.WhiteSmoke,VerticalAlignment=VerticalAlignment.Center};
        readonly Border bar=new Border{Background=Mint,CornerRadius=new CornerRadius(5),HorizontalAlignment=HorizontalAlignment.Left,Width=0};
        string[] names=>new[]{L["label.linear"],L["card.s_curve"],L["card.concave"],L["label.convex"],L["label.custom"]};
        readonly Action changed;
        readonly int index;
        bool updating;
        DockPanel liveRow;
        public Pedal Model {get;private set;}
        public Border View;
        public StackPanel Diagnostics=>details;
        readonly TextBlock pendingLabel=T("Alterado",12,Brushes.Orange);
        public void Pending(bool value){pendingLabel.Visibility=value?Visibility.Visible:Visibility.Collapsed;}
        public readonly Button Save=B("Salvar no pedal");
        public readonly Button Calibrate=B("Calibrar");
        public Pedal Trial;
        bool inCapture;
        double barRatio;
        public void CaptureMode(bool active){
            rendered=false;
            inCapture=active;
            var panel=(StackPanel)View.Child;
            for(int i=panel.Children.IndexOf(liveRow)+1;i<panel.Children.Count;i++)
                if(panel.Children[i]!=chart)panel.Children[i].Visibility=active?Visibility.Collapsed:Visibility.Visible;
            Calibrate.Visibility=active?Visibility.Collapsed:Visibility.Visible;
            if(index==1)((UIElement)chart.Children[0]).Visibility=active?Visibility.Collapsed:Visibility.Visible;
            if(!active){plot.Model=Model;plot.InvalidateVisual();}
        }
        public int UsbMin,UsbMax;
        readonly Locale L;
        public Card(int idx,Action dirty,Locale language)
        {
            L=language;plot.L=L;
            index=idx;changed=dirty;
            var panel=new StackPanel();
            View=new Border{Background=ColorOf("#181F26"),BorderBrush=ColorOf("#3D4B55"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Margin=new Thickness(5,0,5,0),Padding=new Thickness(14),Child=panel};
            var title=T(new[]{L["label.throttle"],L["label.brake"],L["label.clutch"]}[idx],19);title.FontWeight=FontWeights.Bold;
            Calibrate.IsEnabled=false;
            Calibrate.Foreground=Mint;
            Calibrate.ToolTip=L["card.read_usb_settings_and_release_the_pedal"];
            Pending(false);
            pendingLabel.Margin=new Thickness(6,0,6,0);
            panel.Children.Add(Pair(Pair(title,pendingLabel,0),Calibrate,0));
            output.FontWeight=FontWeights.Bold;kg.FontWeight=FontWeights.Bold;
            panel.Children.Add(Pair(output,idx==1?kg:T(""),5));
            panel.Children.Add(new Border{Background=ColorOf("#364550"),Height=10,CornerRadius=new CornerRadius(5),Child=bar,Margin=new Thickness(0,6,0,8)});
            ((Border)bar.Parent).SizeChanged+=(s,e)=>bar.Width=e.NewSize.Width*barRatio;
            output.ToolTip=L["card.actual_usb_output"];
            liveRow=Pair(liveInput,preview,0);
            liveRow.Margin=new Thickness(0,0,0,3);
            liveRow.ToolTip=L["card.input_before_dead_zones_and_predicted_curve"];
            panel.Children.Add(liveRow);
            foreach(var line in new[]{step,range,adc,limits})details.Children.Add(line);
            details.Children.Insert(0,T(title.Text+" · "+new[]{"Z","Y","X"}[idx],16,Mint));
            if(idx==1){
                force.ToolTip=L["card.maximum_brake_load"];
                force.SetResourceReference(FrameworkElement.StyleProperty,"LoadSlider");
                force.LayoutTransform=new RotateTransform(-90);
                force.Margin=new Thickness(0,6,0,17);
                force.ValueChanged+=(s,e)=>{if(!updating)SetForce(force.Value);};
                var rail=new Grid{Width=56,Margin=new Thickness(-15,0,-9,0)};
                Panel.SetZIndex(rail,3);rail.Children.Add(force);
                AddLoadEditor(rail);
                DockPanel.SetDock(rail,Dock.Right);chart.Children.Add(rail);
            }
            var zones=new UniformGrid{Rows=1,Columns=2,Margin=new Thickness(0,5,0,0)};
            for(int i=0;i<2;i++){
                bool lower=i==0;
                var col=new StackPanel{Margin=lower?new Thickness(0,0,4,0):new Thickness(4,0,0,0)};
                var label=T(lower?L["card.lower_zone"]:L["card.upper_zone"],12,Muted);label.Margin=new Thickness(0,0,0,4);
                if(idx==1 && !lower)label.ToolTip=L["card.changing_the_upper_zone_preserves_maximum_load"];
                col.Children.Add(label);
                col.Children.Add(Step(lower?bottom:top,()=>lower?Model.Bottom:Model.Top,v=>SetZone(lower,v)));
                zones.Children.Add(col);
            }
            panel.Children.Add(zones);
            filter.Margin=new Thickness(8,0,8,0);
            filter.ValueChanged+=(s,e)=>{if(!updating){Model.Filter=(int)filter.Value;Update();}};
            filter.ToolTip=L["card.predicted_output_is_shown_before_firmware_smoothing"];
            var slider=Pair(filter,level,0);
            var smoothing=new DockPanel{Margin=new Thickness(0,12,0,0)};
            smoothing.Children.Add(T(L["card.smoothing"],13));smoothing.Children.Add(slider);panel.Children.Add(smoothing);
            var options=new UniformGrid{Columns=5,Rows=1,Margin=new Thickness(-2,5,-2,0)};
            var paths=new[]{"M1,15 L27,1","M1,15 C15,15 13,1 27,1","M1,15 Q3,1 27,1","M1,15 Q25,15 27,1","M1,15 L8,8 14,11 20,3 25,6 28,1"};
            for(int i=0;i<5;i++){
                int type=i;
                var icon=icons[i]=B("");
                icon.Margin=new Thickness(2,0,2,0);
                icon.ToolTip=names[i];
                System.Windows.Automation.AutomationProperties.SetName(icon,names[i]);
                icon.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[i]),StrokeThickness=1.8,Stroke=Muted,Width=30,Height=18};
                icon.Click+=(s,e)=>{Model.Type=type;if(type!=4)Model.Points=Pedal.Preset(type);Update();};
                options.Children.Add(icon);
            }
            var heading=T(L["card.response_curve"],13);heading.Margin=new Thickness(0,10,0,0);
            panel.Children.Add(heading);panel.Children.Add(options);
            chart.Height=224;chart.Margin=new Thickness(0,8,0,4);
            plot.ToolTip=L["card.drag_zone_lines_or_click_a_percentage"];
            plot.Zone=(lower,x)=>SetZone(lower,x);
            var surface=new Grid();
            surface.Children.Add(plot);

            var zoneInput=Number(53);
            zoneInput.HorizontalAlignment=HorizontalAlignment.Left;
            zoneInput.VerticalAlignment=VerticalAlignment.Top;
            zoneInput.Visibility=Visibility.Collapsed;
            surface.Children.Add(zoneInput);
            bool editingLow=false;
            Pedal editingModel=null;
            zoneInput.LostKeyboardFocus+=(s,e)=>{
                int value;
                if(zoneInput.Visibility!=Visibility.Visible)return;
                zoneInput.Visibility=Visibility.Collapsed;
                if(editingModel==Model && int.TryParse(zoneInput.Text,out value))SetZone(editingLow,value);
            };
            zoneInput.KeyDown+=(s,e)=>{
                if(e.Key==Key.Escape || e.Key==Key.Enter){
                    if(e.Key==Key.Escape)editingModel=null;
                    (editingLow?bottom:top).Focus();
                    e.Handled=true;
                }
            };
            plot.OpenZone=lower=>{
                var rect=plot.TagBounds(lower);
                editingModel=Model;editingLow=lower;
                zoneInput.Text=(lower?Model.Bottom:Model.Top).ToString();
                zoneInput.Margin=new Thickness(Math.Max(0,Math.Min(rect.X,plot.ActualWidth-zoneInput.Width)),Math.Max(0,rect.Top-3),0,0);
                zoneInput.Visibility=Visibility.Visible;
                zoneInput.Focus();zoneInput.SelectAll();
            };
            plot.Edit=(n,v)=>{if(v.HasValue && Model.Points[n]!=v.Value){Model.Type=4;Model.Points[n]=v.Value;}Update();};
            chart.Children.Add(surface);panel.Children.Add(chart);
            input.Foreground=Mint;
            var pointRow=Pair(Pair(T(L["label.input"],13,Muted),input,0),Pair(T(L["card.output"],13,Muted),point,0),6);
            pointRow.ToolTip=L["card.input_is_travel_after_dead_zones_output"];
            panel.Children.Add(pointRow);

            BindBox(point,v=>{int y=(int)Math.Min(100,Math.Round(v));if(y!=Model.Points[plot.Selected]){Model.Points[plot.Selected]=y;Model.Type=4;Update();}},Show);
            invert.Click+=(s,e)=>{Model.Inverted=invert.IsChecked==true;Update();};
            invert.Margin=new Thickness(0);
            Save.IsEnabled=false;
            Save.Foreground=Mint;
            Save.ToolTip=L["card.save_calibration_zones_smoothing_and_curve_to"];
            panel.Children.Add(Pair(invert,Save,10));
            Load(new Pedal{Filter=2});
        }
        readonly TextBlock loadLabel=T("",11,Mint);
        readonly Border loadTag=new Border{Background=ColorOf("#203B40"),CornerRadius=new CornerRadius(4),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Padding=new Thickness(2,0,2,0),Height=21,Cursor=Cursors.Hand,Focusable=true,
            ToolTip="Carga máxima do freio · Clique para editar"};
        void AddLoadEditor(Grid surface){
            loadTag.Child=loadLabel;
            Panel.SetZIndex(loadTag,2);
            Panel.SetZIndex(mass,2);
            loadTag.SizeChanged+=(s,e)=>PositionLoad();
            surface.Children.Add(loadTag);
            mass.HorizontalAlignment=HorizontalAlignment.Center;
            mass.VerticalAlignment=VerticalAlignment.Top;
            mass.Visibility=Visibility.Collapsed;
            surface.Children.Add(mass);
            Pedal editing=null;
            Action open=()=>{
                editing=Model;
                mass.Text=(Model.Limit*factor).ToString("0.#",Pt);
                mass.Margin=new Thickness(0,Math.Max(0,loadTag.Margin.Top-3),0,0);
                loadTag.Visibility=Visibility.Collapsed;
                mass.Visibility=Visibility.Visible;
                mass.Focus();mass.SelectAll();
            };
            loadTag.MouseLeftButtonDown+=(s,e)=>{open();e.Handled=true;};
            loadTag.KeyDown+=(s,e)=>{if(e.Key==Key.Enter || e.Key==Key.Space){open();e.Handled=true;}};
            mass.KeyDown+=(s,e)=>{
                if(e.Key!=Key.Enter && e.Key!=Key.Escape)return;
                if(e.Key==Key.Escape)editing=null;
                force.Focus();e.Handled=true;
            };
            mass.LostKeyboardFocus+=(s,e)=>{
                double v;
                mass.Visibility=Visibility.Collapsed;
                loadTag.Visibility=Visibility.Visible;
                if(editing!=null && editing==Model && double.TryParse(mass.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v))SetForce(v/factor);
                editing=null;
            };
            plot.SizeChanged+=(s,e)=>PositionLoad();
        }
        void PositionLoad(){
            if(index!=1 || plot.ActualHeight<70 || plot.Model==null)return;
            double h=plot.ActualHeight-35;
            double thumb=12+h*(force.Maximum-force.Value)/(force.Maximum-force.Minimum);
            double y=thumb>=loadTag.Height+9?thumb-loadTag.Height-9:thumb+9;
            loadTag.Margin=new Thickness(0,y,0,0);
            double width=Math.Max(loadTag.ActualWidth,mass.Width);
            plot.LoadBounds=new Rect(plot.ActualWidth+13-width/2,y,width,loadTag.Height);
            plot.InvalidateVisual();
        }
        void SetForce(double v){if(Math.Abs(Model.Limit-v)<0.051)return;Model.Target=Math.Round(Math.Max(1,Math.Min(200,v)),1);Update();}
        public void Load(Pedal p){Model=p.Copy();plot.Guide=null;liveInput.Text=L["card.input"];preview.Text=L["card.predicted_output"];Show();}
        void Update(){Show();changed();}
        void Show(){
            ModelRevision++;
            rendered=false;
            updating=true;
            bottom.Text=Model.Bottom.ToString();top.Text=Model.Top.ToString();
            filter.Maximum=Math.Max(5,Model.Filter);filter.Value=Model.Filter;level.Text=Model.Filter.ToString();
            for(int i=0;i<icons.Length;i++){
                icons[i].Background=ColorOf(i==Model.Type?"#164842":"#202D37");
                ((System.Windows.Shapes.Path)icons[i].Content).Stroke=i==Model.Type?Mint:Muted;
            }
            plot.Model=Model;plot.InvalidateVisual();input.Text=(10*plot.Selected)+L.Percent;
            point.Text=Model.Points[plot.Selected].ToString();
            invert.IsChecked=Model.Inverted;
            force.Maximum=Math.Max(200,Model.Limit);force.Value=Model.Limit>0?Model.Limit:100;
            loadLabel.Text=Model.Limit>0?(Model.Limit*factor).ToString("0.#",Pt)+" "+unit.Text:"— "+unit.Text;
            PositionLoad();
            updating=false;
        }
        public void Relabel(){
            rendered=false;
            loadLabel.Text=Model.Limit>0?(Model.Limit*factor).ToString("0.#",Pt)+" "+unit.Text:"— "+unit.Text;
            input.Text=(10*plot.Selected)+L.Percent;
            plot.InvalidateVisual();
        }
        public void MonitorOnly(bool passive){
            var visible=passive?Visibility.Collapsed:Visibility.Visible;
            Calibrate.Visibility=visible;
            if(index==1)kg.Visibility=visible;
            var panel=(StackPanel)View.Child;
            for(int i=panel.Children.IndexOf(liveRow);i<panel.Children.Count;i++)panel.Children[i].Visibility=visible;
        }
        internal int ModelRevision {get;private set;}
        bool rendered;
        double? lastOutput;
        int? lastRaw,lastZero;
        string lastLanguage;
        public void Tick(double? actual,int? raw,int? zero)
        {
            // Compare exact samples. Calibration samples are collected independently.
            if(!inCapture && Trial==null && rendered && lastLanguage==L.Code &&
               lastOutput==actual && lastRaw==raw && lastZero==zero)return;
            rendered=!inCapture && Trial==null;
            lastLanguage=L.Code;lastOutput=actual;lastRaw=raw;lastZero=zero;
            Observe(actual,raw);
            output.Text=actual.HasValue?actual.Value.ToString("F1",Pt)+L.Percent:"—";
            barRatio=(actual??0)/100;
            if(index==1)kg.Text=raw.HasValue && zero.HasValue?"≈ "+FormatLoad(Pedal.Kg(raw.Value,zero.Value)):"— "+unit.Text;
            var m=Trial??Model;
            if(plot.Model!=m){plot.Model=m;plot.InvalidateVisual();}
            double span=m.Target.HasValue?m.Target.Value*Pedal.CountsPerKg/(1-m.Top/100.0):m.Max-m.Min;
            double p=raw.HasValue && span>0?Math.Max(0,Math.Min(100,(raw.Value-m.Min)*100/span)):double.NaN;
            double? old=plot.Guide;
            double value=raw.HasValue?m.Preview(raw.Value):double.NaN;
            bool valid=!double.IsNaN(p) && !double.IsNaN(value);
            plot.Guide=valid?(double?)p:null;
            if(old!=plot.Guide)plot.InvalidateVisual();
            if(inCapture && Trial!=null){
                output.Text=valid?value.ToString("F1",Pt)+L.Percent:"—";
                barRatio=(valid?value:0)/100;
                if(index==1 && raw.HasValue && Trial!=null)kg.Text="≈ "+FormatLoad(Pedal.Kg(raw.Value,Trial.Min));
            }
            bar.Width=((Border)bar.Parent).ActualWidth*barRatio;
            liveInput.Text=L["card.input_alt"]+(valid?p.ToString("F1",Pt)+L.Percent:"—");
            preview.Text=inCapture && Trial!=null?L["card.usb_output_alt"]+(actual.HasValue?actual.Value.ToString("F1",Pt)+L.Percent:"—"):
                L["card.predicted_output_alt"]+(valid?value.ToString("F1",Pt)+L.Percent:"—");
        }
    }
}

