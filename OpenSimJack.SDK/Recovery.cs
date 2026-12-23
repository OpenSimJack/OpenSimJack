// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.ComponentModel;
using System.Threading;

namespace OpenSimJack.SDK {
 public static class Recovery {
    static string Device(string serial){
        if(!PedalWrite.Valid(serial))throw new InvalidOperationException("Identidade USB inválida.");
        return @"USB\VID_314B&PID_012A\"+serial;
    }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Locate_DevNodeW(out uint handle,string id,uint flags);
    public static bool Present(string serial){uint dev;return CM_Locate_DevNodeW(out dev,Device(serial),0)==0;}
    public static string Utility(){
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return Path.Combine(windows,Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess?"Sysnative":"System32","pnputil.exe");
    }
    internal static string Restart(string serial){
        var Id=Device(serial);
        if(!Present(serial))return "Instância USB dos pedais ausente. Reinício cancelado.";
        var folder=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var exe=Utility();
        if(!File.Exists(exe))return "PnPUtil não encontrado em "+exe;
        var psi=new ProcessStartInfo(exe,"/restart-device \""+Id+"\""){
            UseShellExecute=true,Verb="runas",WorkingDirectory=folder,WindowStyle=ProcessWindowStyle.Hidden
        };
        try{
            using(var p=Process.Start(psi)){
                if(p==null || !p.WaitForExit(15000))return "Reinício não confirmado no prazo.";
                if(p.ExitCode!=0)return "PnPUtil retornou código "+p.ExitCode+".";
            }
        }catch(Win32Exception ex){
            return ex.NativeErrorCode==1223?"Permissão de administrador recusada.":"Falha no PnPUtil ("+ex.NativeErrorCode+") em "+exe+" — "+ex.Message;
        }
        return null;
    }
    public sealed class Silent : TimeoutException {}
    public static string Verify(bool enabled,Func<string> read,Func<string> restart,Func<bool> stop,Action<int> delay){
        int silent=0;
        bool attempted=false;
        string last="";
        for(int pass=0;pass<2;pass++){
            delay(3000);
            for(int i=0;i<5;i++){
                if(stop())return "Verificação interrompida. Releia a configuração.";
                try{
                    var result=read();
                    return (attempted?"Após reinício USB pelo Windows.\n":"")+result;
                }catch(Silent){
                    silent++;last="Sem telemetria MI_01.";
                }catch(InvalidOperationException ex){
                    return "Releitura não validada. "+ex.Message;
                }catch(Exception ex){silent=0;last=ex.Message;}
                if(enabled && !attempted && silent>=3 && !stop()){
                    attempted=true;
                    var error=restart();
                    if(error!=null)return error+" Gravação sem verificação. Não repita. Releia os pedais.";
                    break;
                }
                if(i<4)delay(900);
            }
            if(!attempted)break;
        }
        return "Dois ACKs recebidos. "+last+" Não repita a gravação. Verifique a conexão e releia.";
    }
 }
}
