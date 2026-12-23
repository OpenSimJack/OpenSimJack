// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;

namespace OpenSimJack.SDK
{
    // A sweep checks the joystick output. It cannot prove physical presence.
    public sealed class Travel
    {
        public int? Low, High;
        public double? Bottom, Peak;
        public int Stage {get;private set;}
        public void Reset(){Low=High=null;Bottom=Peak=null;Stage=0;}
        public void Sample(double? output,int? raw)
        {
            if(!output.HasValue){Reset();return;}
            if(raw.HasValue){
                Low=Math.Min(Low??raw.Value,raw.Value);
                High=Math.Max(High??raw.Value,raw.Value);
            }else Low=High=null;
            double v=output.Value;
            Bottom=Math.Min(Bottom??v,v);
            Peak=Math.Max(Peak??v,v);
            if(Stage==0 && (v<=2 || v>=98))Stage=v<=2?1:2;
            else if(Stage==1 && v>=98)Stage=3;
            else if(Stage==2 && v<=2)Stage=4;
            else if((Stage==3 && v<=2)||(Stage==4 && v>=98))Stage=5;
        }
    }
}
