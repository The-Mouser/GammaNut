/* A stand-in for NVIDIA's nvapi64.dll, for throwaway test machines without an NVIDIA card. It offers the few
   calls that GammaNut makes, for every monitor that Windows shows. It can end the program in the middle of a
   call, which looks to GammaNut like a system crash, and it can log the calls. It proves nothing about how the
   real driver behaves.

   NVAPI_LOG    a file that gets one line for each start of the driver and each change
   NVAPI_CRASH  "start" or "vibrance": the call that ends the program */
#include <windows.h>
#include <stdio.h>
#include <string.h>

typedef struct { unsigned int version; int current, min, max; } Dvc;
typedef struct { unsigned int version; int current, min, max, normal; } DvcEx;
typedef struct { unsigned int version; int current, normal; } Hue;

static int vibrance[16];
static int hue[16];

static void note(const char *call)
{
    char path[MAX_PATH], crash[32], line[64];
    DWORD written;
    if (GetEnvironmentVariableA("NVAPI_LOG", path, sizeof path))
    {
        HANDLE file = CreateFileA(path, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_ALWAYS, 0, NULL);
        int length = sprintf(line, "%s %llu\r\n", call, (unsigned long long)GetTickCount64());
        WriteFile(file, line, length, &written, NULL);
        CloseHandle(file);
    }
    if (GetEnvironmentVariableA("NVAPI_CRASH", crash, sizeof crash) && strcmp(crash, call) == 0)
        TerminateProcess(GetCurrentProcess(), 99);
}

static int slot(void *display) { return (int)((INT_PTR)display - 1) & 15; }

static int start(void) { note("start"); return 0; }

static int cards(void **handles, unsigned int *count) { handles[0] = (void *)1; *count = 1; return 0; }

static int find(int index, char *name)
{
    DISPLAY_DEVICEA device = { sizeof device };
    for (DWORD i = 0; EnumDisplayDevicesA(NULL, i, &device, 0); i++, device.cb = sizeof device)
    {
        if (!(device.StateFlags & DISPLAY_DEVICE_ACTIVE) || index-- > 0) continue;
        if (name) strcpy(name, device.DeviceName);
        return 0;
    }
    return -7;
}

static int displays(int index, void **display) { *display = (void *)(INT_PTR)(index + 1); return find(index, NULL); }
static int display_name(void *display, char *name) { return find(slot(display), name); }
static int version(unsigned int *number, char *branch) { *number = 59999; strcpy(branch, "stand-in"); return 0; }

static int get_dvc_ex(void *display, unsigned int output, DvcEx *info)
{
    if (info->version != (sizeof *info | 1 << 16)) return -9;
    info->current = vibrance[slot(display)] + 50;
    info->min = 0;
    info->max = 100;
    info->normal = 50;
    return 0;
}

static int set_dvc_ex(void *display, unsigned int output, DvcEx *info)
{
    note("vibrance");
    if (info->version != (sizeof *info | 1 << 16) || info->current < 0 || info->current > 100) return -5;
    vibrance[slot(display)] = info->current - 50;
    return 0;
}

static int get_hue(void *display, unsigned int output, Hue *info)
{
    if (info->version != (sizeof *info | 1 << 16)) return -9;
    info->current = hue[slot(display)];
    info->normal = 0;
    return 0;
}

static int set_hue(void *display, unsigned int output, int angle)
{
    note("hue");
    if (angle < 0 || angle > 359) return -5;
    hue[slot(display)] = angle;
    return 0;
}

__declspec(dllexport) void *nvapi_QueryInterface(unsigned int id)
{
    switch (id)
    {
        case 0x0150E828: return (void *)start;
        case 0xE5AC921F: return (void *)cards;
        case 0x9ABDD40D: return (void *)displays;
        case 0x22A78B05: return (void *)display_name;
        case 0x2926AAAD: return (void *)version;
        case 0x0E45002D: return (void *)get_dvc_ex;
        case 0x4A82C2B1: return (void *)set_dvc_ex;
        case 0x95B64341: return (void *)get_hue;
        case 0xF5A0F22C: return (void *)set_hue;
        default: return NULL;
    }
}
