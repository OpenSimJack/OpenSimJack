// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Text;
namespace OpenSimJack.SDK {
 public sealed class ConfigReader {
    byte[] first;
    long timestamp;
    public string Status="Aguardando blocos de configuração.";
    public bool CrcMismatch {get;private set;}
    public bool Valid;
    public void Accept(byte[] report,long ms){
        if(report.Length!=64 || report[0]!=3)return;
        Valid=false;CrcMismatch=false;
        if(report[1]==0){
            first=(byte[])report.Clone();
            timestamp=ms;
            Status="Bloco 03 00 recebido. Aguardando 03 01.";
            return;
        }
        byte[] b=first;
        first=null;
        if(b==null || report[1]!=1 || ms<timestamp || ms-timestamp>2000){
            Status="Sequência incompleta. Feche o SimJack Control e consulte novamente.";
            return;
        }
        int crc=0;
        for(int j=2;j<64;j++){
            crc^=b[j];
            for(int k=0;k<8;k++)crc=(crc>>1)^((crc&1)==1?0xA001:0);
        }
        if(crc!=BitConverter.ToUInt16(report,2)){
            CrcMismatch=true;Status="CRC divergente. Dados descartados.";
            return;
        }
        int version=BitConverter.ToUInt16(b,62);
        if(version!=0x206){Status="Formato ainda não validado: "+version.ToString("X4");return;}
        var s=new StringBuilder(String.Format("Recebida via USB   •   Versão 0x{0:X4}   •   CRC 0x{1:X4} confere",version,crc));
        for(int i=2;i>=0;i--){
            s.AppendFormat("\n\n{0}   •   Zona inferior {1}%   /   superior {2}%   •   Filtro {3}   •   Curva {4}",
                i==2?"Acelerador":i==1?"Freio":"Embreagem (X)",b[44+i],b[41+i],b[38+i],b[35+i]);
            s.AppendFormat("\nLimites {0} a {1}\nPontos   ",BitConverter.ToInt16(b,56+2*i),BitConverter.ToInt16(b,50+2*i));
            for(int j=0;j<11;j++)s.Append(b[2+i*11+j]).Append(" ");
        }
        Valid=true;
        Status=s.ToString();
    }
 }
}


