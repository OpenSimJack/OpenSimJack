// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Linq;

namespace OpenSimJack.SDK
{
    // Calibration and local preview model.
    public sealed class Pedal
    {
        public int Bottom,Top,Filter,Type,Min,Max;
        public int[] Points=Preset(0);
        public bool Inverted;
        public double? Target;
        public const double CountsPerKg=270.0;
        public static double Kg(int raw,int min) => Math.Max(0,(raw-min)/CountsPerKg);
        public double Limit => Target ?? LimitFromAdc();
        public double LimitFromAdc() => Kg(Max-(Max-Min)*Top/100,Min);
        // Convert the desired end of the useful range into a stored ADC maximum.
        // The device removes floor(span * top / 100) at the upper end.
        public int MaximumForWrite(int index){
            if(!Target.HasValue)return Max;
            if(index!=1 || Top<0 || Top>=100 || !(Target>=1 && Target<=200))
                throw new InvalidOperationException("Carga inválida para este canal.");

            int counts=(int)Math.Round(Target.Value*CountsPerKg,MidpointRounding.AwayFromZero);
            int span=counts*100/(100-Top);
            if(span<500 || Min+span>short.MaxValue)
                throw new InvalidOperationException("Carga fora da faixa ADC. Ajuste a carga máxima.");
            return Min+span;
        }
        public static Pedal Decode(byte[] b,int index)
        {
            if (b==null || b.Length!=64 || b[0]!=3 || b[1]!=0 || index<0 || index>2 ||
                BitConverter.ToUInt16(b,62)!=0x206)throw new ArgumentException("Formato inválido");
            int i=2-index;
            var p=new Pedal {Bottom=b[44+i],Top=b[41+i],Filter=b[38+i],Type=b[35+i],
                Min=BitConverter.ToInt16(b,56+i*2), Max=BitConverter.ToInt16(b,50+i*2),
                Points=b.Skip(2+11*i).Take(11).Select(x=>(int)x).ToArray()};
            if(p.Bottom+p.Top>=100 || p.Type>4 || p.Points.Any(v=>v>100))
                throw new ArgumentException("Parâmetros fora da faixa suportada");
            return p;
        }
        public Pedal Copy(){
            var p=(Pedal)MemberwiseClone(); p.Points=(int[])Points.Clone();return p;
        }
        public bool Same(Pedal p) => Inverted==p.Inverted && SameDeviceSettings(p);
        public bool SameDeviceSettings(Pedal p) => Min==p.Min && Max==p.Max && Bottom==p.Bottom && Top==p.Top && Filter==p.Filter &&
            Type==p.Type && Target==p.Target && Points.SequenceEqual(p.Points);
        public static int[] Preset(int type)
        {
            if(type<0 || type>3)throw new ArgumentOutOfRangeException();
            return Enumerable.Range(0,11).Select(i=>{
                double x=i/10.0;
                double y=type==1?x*x*(3-2*x):type==2?Math.Sqrt(x):type==3?x*x:x;
                return (int)Math.Round(100*y);
            }).ToArray();
        }
        public double Preview(int raw)
        {
            if(Max<=Min)return double.NaN;
            double span=Target.HasValue ? Target.Value*CountsPerKg/(1-Top/100.0):Max-Min;
            double from=Min+Math.Floor(span*Bottom/100);
            double to=Target.HasValue?Min+Target.Value*CountsPerKg:Max-Math.Floor(span*Top/100);
            if(to<=from)return double.NaN;
            if(Bottom>0 && raw<=from)return Inverted?100:0;
            if(Top>0 && raw>=to)return Inverted?0:100;
            double pos=Math.Max(0,Math.Min(10,(raw-from)*10.0/(to-from)));
            int j=Math.Min(9,(int)pos);
            double y=Points[j]+(pos-j)*(Points[j+1]-Points[j]);
            return Inverted?100-y:y;
        }
    }
}
