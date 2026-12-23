// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Linq;
using System.Threading;
using HidSharp;

namespace OpenSimJack.SDK
{
    public static class Joystick
    {
        // Display order: throttle (Z), brake (Y), clutch (X).
        public static double Percent(byte[] report, int pedal)
        {
            if (report == null || report.Length != 7 || report[0] != 1 || pedal < 0 || pedal > 2)
                throw new ArgumentException("Invalid joystick report or axis");
            int value = BitConverter.ToInt16(report, 5 - 2 * pedal);
            return Math.Max(0, (value + 32767) * 100.0 / 65534);
        }

        public static void Monitor(CancellationToken cancel, Action<byte[]> sample, Action<string> disconnected, bool sensors=false, Action<UsbError,string> report=null)
        {
            while (!cancel.IsCancellationRequested)
            {
                UsbError code=UsbError.INVALID_REPORT;
                string reason = "Relatório inválido";
                try
                {
                    var devices = ControllerInfo.Find(sensors);
                    if (devices.Length != 1) {code=devices.Length==0?UsbError.USB_DISCONNECTED:UsbError.DEVICE_MISMATCH; reason = devices.Length == 0 ? "Desconectado" : "Vários dispositivos";}
                    else if (devices[0].GetMaxInputReportLength() != (sensors?64:7)) reason = "Formato desconhecido";
                    else using (var stream = devices[0].Open())
                    {
                        stream.ReadTimeout = 400;
                        byte[] buf = new byte[sensors?64:7];
                        while (!cancel.IsCancellationRequested)
                        {
                            int n=stream.Read(buf,0,buf.Length);
                            if(sensors && n>0 && buf[0]!=2)continue;
                            if(n!=buf.Length || buf[0]!=(sensors?2:1))break;
                            if(sensors && BitConverter.ToUInt32(buf,31)!=0x44414A53)break;
                            sample(buf);
                        }
                    }
                }
                catch (TimeoutException) { code=UsbError.USB_TIMEOUT; reason = "Sem sinal"; }
                catch (Exception) { code=UsbError.USB_FAILURE; reason = "USB indisponível"; }
                if (cancel.IsCancellationRequested) return;
                report?.Invoke(code,reason);
                disconnected?.Invoke(reason);
                if (cancel.WaitHandle.WaitOne(800)) return;
            }
        }
    }
}



