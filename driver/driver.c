// wmffvhid - virtualis HID jatekvezerlo force feedbackkel (UMDF 2).
// Col01: joystick + HID PID (a jatekok ezt latjak). Col02: csatorna a WheelLab fele:
//   feature 0x20: a program kuldi a kormany allapotat
//   input   0x21: a driver adja tovabb a jatek force feedback csomagjait
#include <windows.h>
#include <wdf.h>
#include <hidport.h>
#include "reportdesc.h"

#define IN_SIZE    6      // ID 1 + X(2) + Y + Z + gombok
#define APP_SIZE   7      // ID 0x20 + 6 bajt
#define FFB_SIZE   20     // ID 0x21 + hossz + 18 bajt
#define FFB_DATA   18
#define RING       256
#define MAX_BLOCKS 40

static const HID_DESCRIPTOR HidDesc = {
    0x09, 0x21, 0x0100, 0x00, 0x01, { { 0x22, sizeof(ReportDesc) } }
};

typedef struct _DEVICE_CONTEXT {
    WDFQUEUE ReadQueue;
    UCHAR Report[IN_SIZE];
    UCHAR Ring[RING][FFB_SIZE];
    ULONG Head, Count;
    UCHAR Used[MAX_BLOCKS + 1];
    UCHAR BlockIndex, BlockStatus;
} DEVICE_CONTEXT;
WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(DEVICE_CONTEXT, GetContext)

DRIVER_INITIALIZE DriverEntry;
EVT_WDF_DRIVER_DEVICE_ADD EvtDeviceAdd;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL EvtIoControl;

static NTSTATUS CopyOut(WDFREQUEST Request, const void *data, size_t len)
{
    WDFMEMORY mem;
    size_t room;
    NTSTATUS st = WdfRequestRetrieveOutputMemory(Request, &mem);
    if (!NT_SUCCESS(st)) return st;
    WdfMemoryGetBuffer(mem, &room);
    if (room < len) return STATUS_INVALID_BUFFER_SIZE;
    st = WdfMemoryCopyFromBuffer(mem, 0, (PVOID)data, len);
    if (NT_SUCCESS(st)) WdfRequestSetInformation(Request, len);
    return st;
}

static NTSTATUS GetInput(WDFREQUEST Request, UCHAR **data, size_t *len)
{
    WDFMEMORY mem;
    NTSTATUS st = WdfRequestRetrieveInputMemory(Request, &mem);
    if (!NT_SUCCESS(st)) return st;
    *data = (UCHAR *)WdfMemoryGetBuffer(mem, len);
    return *len >= 1 ? STATUS_SUCCESS : STATUS_INVALID_PARAMETER;
}

// Jatek -> program: azonnal tovabbitjuk, vagy sorba tesszuk
static void PushFfb(DEVICE_CONTEXT *ctx, const UCHAR *data, size_t len)
{
    UCHAR *slot;
    WDFREQUEST read;

    if (ctx->Count == RING) { ctx->Head = (ctx->Head + 1) % RING; ctx->Count--; }
    slot = ctx->Ring[(ctx->Head + ctx->Count) % RING];
    if (len > FFB_DATA) len = FFB_DATA;
    RtlZeroMemory(slot, FFB_SIZE);
    slot[0] = 0x21;
    slot[1] = (UCHAR)len;
    RtlCopyMemory(slot + 2, data, len);
    ctx->Count++;

    if (NT_SUCCESS(WdfIoQueueRetrieveNextRequest(ctx->ReadQueue, &read))) {
        WdfRequestComplete(read, CopyOut(read, ctx->Ring[ctx->Head], FFB_SIZE));
        ctx->Head = (ctx->Head + 1) % RING;
        ctx->Count--;
    }
}

static void NewEffect(DEVICE_CONTEXT *ctx, UCHAR type)
{
    UCHAR i, msg[3];

    ctx->BlockIndex = 0;
    ctx->BlockStatus = 2;               // tele
    for (i = 1; i <= MAX_BLOCKS; i++) {
        if (!ctx->Used[i]) {
            ctx->Used[i] = 1;
            ctx->BlockIndex = i;
            ctx->BlockStatus = 1;       // sikeres
            break;
        }
    }
    msg[0] = 5; msg[1] = type; msg[2] = ctx->BlockIndex;
    PushFfb(ctx, msg, sizeof(msg));
}

static void OutputReport(DEVICE_CONTEXT *ctx, const UCHAR *data, size_t len)
{
    if (len >= 2 && data[0] == 0x0B) {                       // Block Free
        if (data[1] == 0xFF) RtlZeroMemory(ctx->Used, sizeof(ctx->Used));
        else if (data[1] <= MAX_BLOCKS) ctx->Used[data[1]] = 0;
    }
    if (len >= 2 && data[0] == 0x0C && data[1] == 4)         // Device Reset
        RtlZeroMemory(ctx->Used, sizeof(ctx->Used));
    PushFfb(ctx, data, len);
}

NTSTATUS DriverEntry(PDRIVER_OBJECT DriverObject, PUNICODE_STRING RegistryPath)
{
    WDF_DRIVER_CONFIG config;
    WDF_DRIVER_CONFIG_INIT(&config, EvtDeviceAdd);
    return WdfDriverCreate(DriverObject, RegistryPath, WDF_NO_OBJECT_ATTRIBUTES, &config, WDF_NO_HANDLE);
}

NTSTATUS EvtDeviceAdd(WDFDRIVER Driver, PWDFDEVICE_INIT DeviceInit)
{
    WDF_OBJECT_ATTRIBUTES attr;
    WDF_IO_QUEUE_CONFIG queue;
    WDFDEVICE device;
    DEVICE_CONTEXT *ctx;
    NTSTATUS st;
    UNREFERENCED_PARAMETER(Driver);

    WdfFdoInitSetFilter(DeviceInit);
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attr, DEVICE_CONTEXT);
    st = WdfDeviceCreate(&DeviceInit, &attr, &device);
    if (!NT_SUCCESS(st)) return st;

    ctx = GetContext(device);
    ctx->Report[0] = 1;
    ctx->Report[1] = 0x00; ctx->Report[2] = 0x08;   // kozep
    ctx->Report[3] = 0xFF; ctx->Report[4] = 0xFF;   // pedalok elengedve
    ctx->Report[5] = 0;

    // A soros sor miatt a kezelok nem futnak egyszerre, nem kell zarolas.
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&queue, WdfIoQueueDispatchSequential);
    queue.EvtIoDeviceControl = EvtIoControl;
    st = WdfIoQueueCreate(device, &queue, WDF_NO_OBJECT_ATTRIBUTES, WDF_NO_HANDLE);
    if (!NT_SUCCESS(st)) return st;

    WDF_IO_QUEUE_CONFIG_INIT(&queue, WdfIoQueueDispatchManual);
    return WdfIoQueueCreate(device, &queue, WDF_NO_OBJECT_ATTRIBUTES, &ctx->ReadQueue);
}

VOID EvtIoControl(WDFQUEUE Queue, WDFREQUEST Request, size_t OutLen, size_t InLen, ULONG Code)
{
    DEVICE_CONTEXT *ctx = GetContext(WdfIoQueueGetDevice(Queue));
    NTSTATUS st = STATUS_NOT_IMPLEMENTED;
    UCHAR *data;
    size_t len;
    UNREFERENCED_PARAMETER(OutLen);
    UNREFERENCED_PARAMETER(InLen);

    switch (Code) {
    case IOCTL_HID_GET_DEVICE_DESCRIPTOR:
        st = CopyOut(Request, &HidDesc, HidDesc.bLength);
        break;
    case IOCTL_HID_GET_DEVICE_ATTRIBUTES: {
        HID_DEVICE_ATTRIBUTES a;
        RtlZeroMemory(&a, sizeof(a));
        a.Size = sizeof(a); a.VendorID = 0x046D; a.ProductID = 0xC291; a.VersionNumber = 0x0200;
        st = CopyOut(Request, &a, sizeof(a));
        break;
    }
    case IOCTL_HID_GET_REPORT_DESCRIPTOR:
        st = CopyOut(Request, ReportDesc, sizeof(ReportDesc));
        break;
    case IOCTL_HID_READ_REPORT:
        if (ctx->Count) {
            st = CopyOut(Request, ctx->Ring[ctx->Head], FFB_SIZE);
            if (NT_SUCCESS(st)) { ctx->Head = (ctx->Head + 1) % RING; ctx->Count--; }
            break;
        }
        st = WdfRequestForwardToIoQueue(Request, ctx->ReadQueue);
        if (NT_SUCCESS(st)) return;
        break;
    case IOCTL_UMDF_HID_GET_INPUT_REPORT:
        st = CopyOut(Request, ctx->Report, IN_SIZE);
        break;
    case IOCTL_HID_WRITE_REPORT:
    case IOCTL_UMDF_HID_SET_OUTPUT_REPORT:
        st = GetInput(Request, &data, &len);
        if (!NT_SUCCESS(st)) break;
        OutputReport(ctx, data, len);
        WdfRequestSetInformation(Request, len);
        break;
    case IOCTL_UMDF_HID_SET_FEATURE:
        st = GetInput(Request, &data, &len);
        if (!NT_SUCCESS(st)) break;
        if (data[0] == 0x20 && len >= APP_SIZE) {
            WDFREQUEST read;
            RtlCopyMemory(ctx->Report + 1, data + 1, IN_SIZE - 1);
            if (NT_SUCCESS(WdfIoQueueRetrieveNextRequest(ctx->ReadQueue, &read)))
                WdfRequestComplete(read, CopyOut(read, ctx->Report, IN_SIZE));
        } else if (data[0] == 5 && len >= 2) {
            NewEffect(ctx, data[1]);
        } else {
            st = STATUS_INVALID_PARAMETER;
            break;
        }
        WdfRequestSetInformation(Request, len);
        break;
    case IOCTL_UMDF_HID_GET_FEATURE:
        st = GetInput(Request, &data, &len);    // az elso bajt a riport azonosito
        if (!NT_SUCCESS(st)) break;
        if (data[0] == 6) {                     // Block Load
            UCHAR r[5];
            r[0] = 6; r[1] = ctx->BlockIndex; r[2] = ctx->BlockStatus; r[3] = 0xFF; r[4] = 0xFF;
            st = CopyOut(Request, r, sizeof(r));
        } else if (data[0] == 7) {              // PID Pool
            UCHAR r[5];
            r[0] = 7; r[1] = 0xFF; r[2] = 0xFF; r[3] = MAX_BLOCKS; r[4] = 0x03;
            st = CopyOut(Request, r, sizeof(r));
        } else {
            st = STATUS_INVALID_PARAMETER;
        }
        break;
    case IOCTL_HID_GET_STRING: {
        WDFMEMORY mem;
        ULONG id;
        const WCHAR *s;
        st = WdfRequestRetrieveInputMemory(Request, &mem);
        if (!NT_SUCCESS(st)) break;
        st = WdfMemoryCopyToBuffer(mem, 0, &id, sizeof(id));
        if (!NT_SUCCESS(st)) break;
        switch (id & 0xFFFF) {
        case HID_STRING_ID_IMANUFACTURER: s = L"Logitech"; break;
        case HID_STRING_ID_IPRODUCT:      s = L"WingMan Formula Force (virtual)"; break;
        default:                          s = L"1"; break;
        }
        st = CopyOut(Request, s, (wcslen(s) + 1) * sizeof(WCHAR));
        break;
    }
    }
    WdfRequestComplete(Request, st);
}
