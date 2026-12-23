// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
 public sealed class Plot:FrameworkElement {
    internal Locale L;
    public Pedal Model;
    public int Selected=5;
    public double? Guide;
    public Action<int,int?> Edit;
    public Action<bool,int> Zone;
    public Action<bool> OpenZone;
    static readonly Brush Mint=new SolidColorBrush(Color.FromRgb(45,226,197)), Pale=Brushes.LightSteelBlue;
    double W=>Math.Max(1,ActualWidth-51);
    double H=>Math.Max(1,ActualHeight-35);
    Point At(double x,double y)=>new Point(35+x*W/100,12+(100-y)*H/100);
    double Span=>Math.Max(1,100-Model.Top-Model.Bottom);
    double Y(int i)=>Model.Inverted?100-Model.Points[i]:Model.Points[i];
    public Point Node(int i)=>At(Model.Bottom+i*Span/10,Y(i));
    double Lower=>Model.Bottom==0?Y(0):Model.Inverted?100:0;
    double Upper=>Model.Top==0?Y(10):Model.Inverted?0:100;
    public Point Marker(double x){
        if(x<=Model.Bottom)return At(x,Lower);
        if(x>=100-Model.Top)return At(x,Upper);
        double n=Math.Min(10,Math.Max(0,(x-Model.Bottom)*10/Span));
        int j=Math.Min(9,(int)n);
        return At(x,Y(j)+(n-j)*(Y(j+1)-Y(j)));
    }
    FormattedText Label(string s,Brush b)=>new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
        new Typeface("Segoe UI"),11.5,b,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    internal Rect LoadBounds=Rect.Empty;
    int hover=-1;
    void Hover(int i){
        if(i==hover)return;
        hover=i;InvalidateVisual();
    }
    protected override void OnMouseLeave(MouseEventArgs e){
        base.OnMouseLeave(e);Hover(-1);
    }
    Rect[] tags=new Rect[2];
    internal Rect TagBounds(bool lower)=>tags[lower?0:1];
    protected override void OnRender(DrawingContext g){
        g.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        if(Model==null || ActualWidth<60)return;
        var grid=new Pen(new SolidColorBrush(Color.FromRgb(49,63,74)),1);
        for(int i=0;i<=100;i+=10){
            g.DrawLine(grid,At(i,0),At(i,100));g.DrawLine(grid,At(0,i),At(100,i));
            if(i%50==0){
                var t=Label(i+L.Percent,Pale);
                g.DrawText(t,new Point(At(i,0).X-t.Width/2,H+17));
                g.DrawText(t,new Point(32-t.Width,At(0,i).Y-8));
            }
        }
        for(int i=0;i<2;i++){
            bool lower=i==0;
            double x=lower?Model.Bottom:100-Model.Top;
            var start=At(x,100);
            g.DrawRectangle(new SolidColorBrush(Color.FromArgb(48,145,178,217)),null,new Rect(At(i*100,0),start));
            g.DrawLine(new Pen(Pale,1.3){DashStyle=DashStyles.Dash},start,At(x,0));
        }
        var curve=new Pen(Mint,2);
        var lo=At(Model.Bottom,Lower);var hi=At(100-Model.Top,Upper);
        g.DrawLine(curve,At(0,Lower),lo);g.DrawLine(curve,lo,Node(0));
        g.DrawLine(curve,Node(10),hi);g.DrawLine(curve,hi,At(100,Upper));
        for(int i=1;i<=10;i++)g.DrawLine(curve,Node(i-1),Node(i));
        for(int i=0;i<=10;i++)g.DrawEllipse(i==Selected?Brushes.White:Brushes.Black,curve,Node(i),i==Selected?5:3,i==Selected?5:3);
        for(int i=0;i<2;i++){
            bool lower=i==0;
            var start=At(lower?Model.Bottom:100-Model.Top,100);
            string name=lower?L["label.lower"]:L["label.upper"];
            if(W<165)name=lower?L["label.low"]:L["label.high"];
            var text=Label(name+" "+(lower?Model.Bottom:Model.Top)+L.Percent,Pale);
            double w=text.Width+10;
            double inset=W*Span/1000+8;
            double left=lower?start.X+inset:start.X-w-inset;
            if(left<35 || left+w>35+W)left=lower?start.X-w-5:start.X+5;
            left=Math.Max(35,Math.Min(35+W-w,left));
            double top=lower?12+H-23:14;
            if(!LoadBounds.IsEmpty && LoadBounds.IntersectsWith(new Rect(left,top,w,21)))
                left=Math.Max(35,LoadBounds.Left-w-5);
            tags[i]=new Rect(left,top,w,21);
            g.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(hover==i?255:166),36,49,61)),null,tags[i],4,4);
            g.DrawText(text,new Point(left+5,top+2));
        }
        if(Guide.HasValue)g.DrawEllipse(Brushes.Gold,new Pen(Brushes.White,1.4),Marker(Guide.Value),4.8,4.8);
    }
    int drag=-1,edge=-1;
    Point origin;
    bool moved;
    int Near(Point p){
        int nearest=-1;double best=9;
        for(int i=0;i<=10;i++){double d=(Node(i)-p).Length;if(d<best){best=d;nearest=i;}}
        return nearest;
    }
    int Edge(Point p){
        if(p.Y<12 || p.Y>12+H || Near(p)>=0)return -1;
        double a=Math.Abs(p.X-At(Model.Bottom,0).X),b=Math.Abs(p.X-At(100-Model.Top,0).X);
        return Math.Min(a,b)>6?-1:a<b?0:1;
    }
    public void SelectPoint(Point p,int clicks){
        drag=edge=-1;moved=false;origin=p;
        for(int i=0;i<2;i++)if(Near(p)<0 && tags[i].Contains(p)){OpenZone?.Invoke(i==0);return;}
        edge=Edge(p);
        if(edge>=0){if(clicks==2){Zone(edge==0,0);edge=-1;}return;}
        int k=Near(p);
        Selected=k>=0?k:Math.Max(0,Math.Min(10,(int)Math.Round(((p.X-35)*100/W-Model.Bottom)*10/Span)));
        if(clicks==1)drag=Selected;
        Edit(Selected,clicks==2 && k>=0?(int?)(10*k):null);
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        SelectPoint(e.GetPosition(this),e.ClickCount);
        if(drag>=0 || edge>=0)CaptureMouse();
        e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        var p=e.GetPosition(this);
        Hover(tags[0].Contains(p)?0:tags[1].Contains(p)?1:-1);
        if(!IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed){
            Cursor=Near(p)>=0?Cursors.SizeNS:tags[0].Contains(p)||tags[1].Contains(p)?Cursors.Hand:Edge(p)>=0?Cursors.SizeWE:Cursors.Arrow;
            return;
        }
        DragTo(p);
    }
    public void DragTo(Point p){
        if(!moved && Math.Abs(edge>=0?p.X-origin.X:p.Y-origin.Y)<3)return;
        moved=true;
        if(edge>=0){
            double percent=(p.X-35)*100/W;
            Zone(edge==0,(int)Math.Round(edge==0?percent:100-percent));
        }else if(drag>=0){
            int y=(int)Math.Round(Math.Max(0,Math.Min(100,100-(p.Y-12)*100/H)));
            Edit(drag,Model.Inverted?100-y:y);
        }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){ReleaseMouseCapture();}
 }
}
