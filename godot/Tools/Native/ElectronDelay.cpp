// The SDK's import library names node.exe. In Electron those same Node
// symbols are exported by the running executable. node-gyp normally wires
// this up via win_delay_load_hook. Our MSVC build has no npm dependency.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <delayimp.h>
#include <cstring>

static FARPROC WINAPI fromElectron(unsigned event, DelayLoadInfo* info) {
    if (event == dliNotePreLoadLibrary && _stricmp(info->szDll, "node.exe") == 0)
        return reinterpret_cast<FARPROC>(GetModuleHandleW(nullptr));
    return nullptr;
}

decltype(__pfnDliNotifyHook2) __pfnDliNotifyHook2 = fromElectron;
