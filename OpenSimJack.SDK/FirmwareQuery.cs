// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace OpenSimJack.SDK {
    public static class FirmwareQuery {
        // Both observed sequences (02 and 07) use the same read-only status request.
        static ushort Crc(byte[] frame){
            int crc=0;
            for(int i=0;i<62;i++){
                crc^=frame[i];
                for(int k=0;k<8;k++)crc=(crc>>1)^((crc&1)==1?0xA001:0);
            }
            return (ushort)crc;
        }
        public static string Read(Func<byte[],int> receive,Action<byte[]> send,Func<bool> cancelled,byte sequence=2){
            if(cancelled())return null;
            var request=new byte[64];
            request[0]=0x30;request[1]=1;request[2]=3;request[3]=sequence;
            ushort crc=Crc(request);
            request[62]=(byte)crc;request[63]=(byte)(crc>>8);
            try{
                send(request);
                var timer=Stopwatch.StartNew();
                var b=new byte[64];
                while(timer.ElapsedMilliseconds<500 && !cancelled()){
                    int n;
                    // A single HID read can expire before the firmware response deadline.
                    try{n=receive(b);}catch(TimeoutException){continue;}
                    if(n!=64 || cancelled() || timer.ElapsedMilliseconds>=500)return null;
                    if(b[0]!=0x30 || b[1]!=1 || b[2]!=0x83 || b[3]!=sequence)continue;
                    if(b[4]!=0 || b[5]!=40 || b[6]!=0 || b[7]!=2 ||
                       Crc(b)!=BitConverter.ToUInt16(b,62))return null;
                    if(b[17]==0 || b[17]==255 || b[18]==255 || b[19]==255)return null;
                    return string.Format(CultureInfo.InvariantCulture,"{0}.{1}.{2}",b[17],b[18],b[19]);
                }
            }catch(TimeoutException){}catch(IOException){}catch(InvalidOperationException){}
            return null;
        }
    }
}

