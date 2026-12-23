// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Linq;
using HidSharp;

namespace OpenSimJack.SDK {
    public sealed class ControllerInfo {
        public readonly int Vid,Pid,Revision;
        public readonly string Product,Serial;
        public ControllerInfo(int vid,int pid,int revision,string product,string serial){
            Vid=vid;Pid=pid;Revision=revision;Product=(product??"").Trim();Serial=serial;
        }
        public bool KnownId => Vid==0x314b && Pid==0x012a;
        public bool KnownName => string.Equals(Product,"Simjack Pedals",StringComparison.OrdinalIgnoreCase);
        public bool CanMonitor => Vid==0x314b && (KnownId || KnownName);
        public bool CanQuery => KnownId && KnownName && Revision==0x0200;
        public const string MinimumFirmware="2.5.1";
        // Extend only after hardware tests. A newer version is not implicitly supported.
        static readonly string[] Verified={"2.5.1"};
        public static string FirmwareWarning(string version){
            Version parsed;
            if(!Version.TryParse(version,out parsed) || parsed.Build<0 || parsed.Revision>=0 ||
               parsed.ToString()!=version)
                return "Não foi possível confirmar o firmware. Clique em Atualizar para tentar novamente.";
            if(parsed.CompareTo(new Version(MinimumFirmware))<0)
                return "Firmware "+version+" incompatível. Versão mínima exigida "+MinimumFirmware+".";
            if(!Verified.Contains(version))
                return "Firmware "+version+" ainda não validado. Ajustes bloqueados até a conclusão dos testes.";
            return null;
        }
        public static bool SupportedFirmware(string version) => FirmwareWarning(version)==null;
        public bool CanWrite(string firmware) => CanQuery && SupportedFirmware(firmware) && PedalWrite.Valid(Serial);
        public string Title => CanMonitor?"SimJack Pedals":"Pedais";
        public string MaskedSerial => PedalWrite.Valid(Serial) && Serial.Length>4?"****"+Serial.Substring(Serial.Length-4):"indisponível";
        public string Description => CanQuery?"Controladora compatível com a testada no SimJack Ultimate":"Controladora não validada";
        public string Details(string firmware){
            return Description+
                "\nProduto USB   "+(Product.Length==0?"indisponível":Product)+"      Firmware   "+(firmware??"indisponível")+
                "\nVID   "+Vid.ToString("X4")+"      PID   "+Pid.ToString("X4")+"      Revisão USB   "+(Revision<0?"—":Revision.ToString("X4"))+
                "      Série USB   "+MaskedSerial;
        }
        internal static ControllerInfo Describe(HidDevice d){
            string product=null,serial=null;int rev=-1;
            try{product=d.GetProductName();}catch(Exception){}
            try{serial=d.GetSerialNumber();}catch(Exception){}
            try{rev=d.ReleaseNumberBcd;}catch(Exception){}
            return new ControllerInfo(d.VendorID,d.ProductID,rev,product,serial);
        }
        static bool Candidate(HidDevice d){
            if(d.ProductID==0x012a)return true;
            try{return string.Equals(d.GetProductName().Trim(),"Simjack Pedals",StringComparison.OrdinalIgnoreCase);}
            catch(Exception){return false;}
        }
        // Never combine axes and sensor data from different controller families.
        internal static HidDevice[] Find(bool sensors){
            var all=DeviceList.Local.GetHidDevices(0x314b,null,null,null)
                .Where(d=>Candidate(d)).ToArray();
            var match=all.Where(d=>d.DevicePath.IndexOf(sensors?"&mi_01#":"&mi_00#",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            if(all.Select(d=>d.ProductID).Distinct().Count()>1)return all;
            return match;
        }
    }
}
