// DirectInput force feedback proba a 046D:C291 eszkozhoz. A WheelLab fusson kozben!
#define DIRECTINPUT_VERSION 0x0800
#include <windows.h>
#include <dinput.h>
#include <stdio.h>
#include <string.h>

static FILE *out;
static IDirectInput8A *di;
static GUID found;
static bool have;

static void say(const char *fmt, ...)
{
    va_list a;
    va_start(a, fmt); vprintf(fmt, a); va_end(a);
    if (out) { va_start(a, fmt); vfprintf(out, fmt, a); va_end(a); fflush(out); }
}

static BOOL CALLBACK OnDevice(const DIDEVICEINSTANCEA *d, void *)
{
    say("Eszkoz: %s  (termek %08lX)\n", d->tszProductName, d->guidProduct.Data1);
    if (d->guidProduct.Data1 == 0xC291046D) { found = d->guidInstance; have = true; }
    return DIENUM_CONTINUE;
}
static BOOL CALLBACK OnObject(const DIDEVICEOBJECTINSTANCEA *o, void *)
{
    say("  objektum: %-20s ofs=%lu flags=%08lX%s\n", o->tszName, o->dwOfs, o->dwFlags,
        (o->dwFlags & DIDOI_FFACTUATOR) ? "  <- FF MOTOR" : "");
    return DIENUM_CONTINUE;
}
static BOOL CALLBACK OnEffect(const DIEFFECTINFOA *e, void *)
{
    say("  effekt: %s\n", e->tszName);
    return DIENUM_CONTINUE;
}

int main()
{
    char path[MAX_PATH] = "";
    if (GetEnvironmentVariableA("USERPROFILE", path, MAX_PATH - 20)) strcat_s(path, "\\Desktop\\ditest.txt");
    fopen_s(&out, path, "w");

    HRESULT hr = DirectInput8Create(GetModuleHandleA(NULL), DIRECTINPUT_VERSION, IID_IDirectInput8A, (void **)&di, NULL);
    say("DirectInput8Create: %08lX\n", hr);
    if (FAILED(hr)) return 1;
    di->EnumDevices(DI8DEVCLASS_GAMECTRL, OnDevice, NULL, DIEDFL_ATTACHEDONLY);
    say("--- csak force feedback eszkozok ---\n");
    di->EnumDevices(DI8DEVCLASS_GAMECTRL, OnDevice, NULL, DIEDFL_ATTACHEDONLY | DIEDFL_FORCEFEEDBACK);
    if (!have) { say("A 046D:C291 nem talalhato.\n"); return 1; }

    IDirectInputDevice8A *dev;
    hr = di->CreateDevice(found, &dev, NULL);
    say("CreateDevice: %08lX\n", hr);
    if (FAILED(hr)) return 1;
    say("SetDataFormat: %08lX\n", dev->SetDataFormat(&c_dfDIJoystick2));
    HWND w = CreateWindowA("STATIC", "ditest", WS_OVERLAPPEDWINDOW, 0, 0, 100, 100, NULL, NULL, GetModuleHandleA(NULL), NULL);
    say("SetCooperativeLevel: %08lX\n", dev->SetCooperativeLevel(w, DISCL_EXCLUSIVE | DISCL_BACKGROUND));

    DIDEVCAPS caps = { sizeof(caps) };
    HRESULT hc = dev->GetCapabilities(&caps);   // elobb a hivas, utana a kiiras
    say("GetCapabilities: %08lX  flags=%08lX  FORCEFEEDBACK=%s\n", hc, caps.dwFlags,
        (caps.dwFlags & DIDC_FORCEFEEDBACK) ? "IGEN" : "NEM");
    dev->EnumObjects(OnObject, NULL, DIDFT_AXIS);
    dev->EnumEffects(OnEffect, NULL, DIEFT_ALL);

    DIPROPDWORD p = { { sizeof(p), sizeof(p.diph), 0, DIPH_DEVICE }, 0 };
    say("Autocenter ki: %08lX\n", dev->SetProperty(DIPROP_AUTOCENTER, &p.diph));
    say("Acquire: %08lX\n", dev->Acquire());
    say("Reset: %08lX\n", dev->SendForceFeedbackCommand(DISFFC_RESET));
    say("Actuators on: %08lX\n", dev->SendForceFeedbackCommand(DISFFC_SETACTUATORSON));

    DWORD axis = DIJOFS_X;
    LONG dir = 0;
    DICONSTANTFORCE cf = { 4000 };
    DIEFFECT e = { sizeof(e) };
    e.dwFlags = DIEFF_CARTESIAN | DIEFF_OBJECTOFFSETS;
    e.dwDuration = 2000000;
    e.dwGain = DI_FFNOMINALMAX;
    e.dwTriggerButton = DIEB_NOTRIGGER;
    e.cAxes = 1;
    e.rgdwAxes = &axis;
    e.rglDirection = &dir;
    e.cbTypeSpecificParams = sizeof(cf);
    e.lpvTypeSpecificParams = &cf;

    IDirectInputEffect *fx = NULL;
    hr = dev->CreateEffect(GUID_ConstantForce, &e, &fx, NULL);
    say("CreateEffect(allando): %08lX\n", hr);
    if (SUCCEEDED(hr) && fx) {
        say("Start +: %08lX\n", fx->Start(1, 0));
        Sleep(2500);
        cf.lMagnitude = -4000;
        say("SetParameters -: %08lX\n", fx->SetParameters(&e, DIEP_TYPESPECIFICPARAMS | DIEP_START));
        Sleep(2500);
        say("Stop: %08lX\n", fx->Stop());
        fx->Release();
    }
    dev->Unacquire();
    dev->Release();
    di->Release();
    say("Kesz. Az eredmeny: %s\n", path);
    if (out) fclose(out);
    return 0;
}
