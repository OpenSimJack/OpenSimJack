// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;

namespace OpenSimJack.SDK {
    public enum UsbError {
        NONE, USB_TIMEOUT, USB_DISCONNECTED, CRC_MISMATCH, FIRMWARE_UNSUPPORTED,
        DEVICE_MISMATCH, SETTINGS_CHANGED, WRITE_UNCONFIRMED, BACKUP_FAILED,
        SOFTWARE_CONFLICT, INVALID_REPORT, CANCELLED, BUSY, READBACK_MISMATCH,
        RECOVERY_FAILED, INVALID_SETTINGS, USB_FAILURE
    }

    // Per operation, never shared between devices. Detail is a fixed protocol stage.
    public sealed class UsbFault {
        public UsbError Code {get;private set;}
        public string Detail {get;private set;}
        public string Report(UsbError code,string detail,string message){
            Code=code;Detail=detail;return message;
        }
        public static UsbError Classify(Exception ex){
            if(ex is TimeoutException)return UsbError.USB_TIMEOUT;
            if(ex is OperationCanceledException)return UsbError.CANCELLED;
            if(ex is IOException)return UsbError.USB_DISCONNECTED;
            return UsbError.USB_FAILURE;
        }
        public override string ToString()=>Code.ToString()+(Detail==null?"":" detail="+Detail);
    }
}
