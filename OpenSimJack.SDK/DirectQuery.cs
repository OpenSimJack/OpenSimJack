// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Diagnostics;
using System.Linq;
using HidSharp;

namespace OpenSimJack.SDK {
 public static class DirectQuery {
    public static string Run(Func<bool> cancelled,Action<byte[]> received=null,Action<string> identity=null,Action<string> firmware=null,Action<ControllerInfo> identified=null,UsbFault fault=null){
        fault=fault??new UsbFault();
        var processes=Process.GetProcessesByName("SimJackControl");
        foreach(var p in processes)p.Dispose();
        if(processes.Length>0)return fault.Report(UsbError.SOFTWARE_CONFLICT,"query","Feche o SimJack Control antes da consulta.");
        var found=ControllerInfo.Find(true);
        if(found.Length!=1)return fault.Report(UsbError.USB_DISCONNECTED,"query","Esperada uma MI_01 dos pedais. Encontradas: "+found.Length);
        var dvc=found[0];
        var controller=ControllerInfo.Describe(dvc);
        identified?.Invoke(controller);
        if(!controller.CanQuery)return fault.Report(UsbError.DEVICE_MISMATCH,"query","Controladora não validada. Apenas monitoramento.");
        if(dvc.GetMaxInputReportLength()!=64 || dvc.GetMaxOutputReportLength()!=64)
            return fault.Report(UsbError.INVALID_REPORT,"query","Tamanhos HID incompatíveis. Consulta cancelada.");
        identity?.Invoke(controller.Serial);
        using(var s=dvc.Open()){
            s.ReadTimeout=150;
            s.WriteTimeout=600;
            byte[] snapshot=null;

            return Exchange(b=>{
                int n=s.Read(b,0,b.Length);
                if(n==64 && b[0]==3 && b[1]==0)snapshot=(byte[])b.Clone();
                return n;
            },b=>s.Write(b,0,b.Length),cancelled,()=>received?.Invoke(snapshot),null,firmware ?? (_=>{}),fault);
        }
    }
    public static string Exchange(Func<byte[],int> receive,Action<byte[]> send,Func<bool> cancelled,Action validated=null,Action silent=null,Action<string> verifyFirmware=null,UsbFault fault=null){
        fault=fault??new UsbFault();
        var timer=Stopwatch.StartNew();
        var config=new ConfigReader();
        var buf=new byte[64];
        int phase=-1;
        long deadline=1500;
        while(timer.ElapsedMilliseconds<deadline){
            if(cancelled())return fault.Report(UsbError.CANCELLED,"query","Consulta interrompida.");
            int n;
            try{n=receive(buf);}catch(TimeoutException){continue;}
            if(n!=64)return fault.Report(UsbError.INVALID_REPORT,"query","Resposta incompleta. Consulta interrompida.");
            if(cancelled())return fault.Report(UsbError.CANCELLED,"query","Consulta interrompida.");
            if(phase==-1){
                if(buf[0]!=2)continue;
                if(BitConverter.ToUInt32(buf,31)!=0x44414A53)return fault.Report(UsbError.INVALID_REPORT,"query","Marcador SJAD ausente. Nenhuma consulta enviada.");
                if(verifyFirmware!=null){
                    var version=FirmwareQuery.Read(receive,send,cancelled);
                    if(cancelled())return fault.Report(UsbError.CANCELLED,"query","Consulta interrompida.");
                    verifyFirmware(version);
                    var warning=ControllerInfo.FirmwareWarning(version);
                    if(warning!=null)return fault.Report(UsbError.FIRMWARE_UNSUPPORTED,"firmware",warning);
                }
            }else{
                if(buf[0]!=3)continue;
                if(buf[1]!=phase)return fault.Report(UsbError.INVALID_REPORT,"query","Bloco fora de ordem. Consulta interrompida.");
                config.Accept(buf,timer.ElapsedMilliseconds);
                if(phase==1 && config.Valid && validated!=null)validated();
                if(phase==1 && !config.Valid)return fault.Report(config.CrcMismatch?UsbError.CRC_MISMATCH:UsbError.INVALID_REPORT,"settings",config.Status);
                if(phase==1)return (config.Valid?"Leitura direta confirmada\n":"")+config.Status;
                if(BitConverter.ToUInt16(buf,62)!=0x0206)return fault.Report(UsbError.INVALID_REPORT,"query","Versão desconhecida. Segunda consulta cancelada.");
            }
            phase++;
            // Windows HID uses the collection's maximum report length. Only ID and page carry data.
            var request=new byte[64];
            request[0]=3;request[1]=(byte)phase;
            send(request);
            deadline=timer.ElapsedMilliseconds+1200;
        }

        if(phase<0 && silent!=null)silent();
        return fault.Report(UsbError.USB_TIMEOUT,"query",phase<0?"Sem telemetria MI_01. Nenhuma consulta enviada.":"Sem resposta ao bloco 03 0"+phase+".");
    }
 }
}








