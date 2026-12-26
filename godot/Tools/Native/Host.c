#define WIN32_LEAN_AND_MEAN
#define _WIN32_WINNT 0x0A00
#include <windows.h>
#include <stdio.h>
#include <io.h>
#include <fcntl.h>
#include "drl_plugin.h"

static char input[131072 + 1], output[65536];

static int fail(const char *where, int code) {
    fprintf(stderr, "%s (%d)\n", where, code);
    return 1;
}

/* One invocation per process. The game checks consent and keeps the DLL
   locked during execution. This process boundary is for fault isolation,
   not a sandbox. Only system dependencies are searched automatically. */
int wmain(int argc, wchar_t **argv) {
    SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX | SEM_NOOPENFILEERRORBOX);
    if (argc != 3) return fail("expected an absolute DLL path and an event", argc);
    char event[64];
    if (!WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, argv[2], -1, event, sizeof event, NULL, NULL))
        return fail("event", (int)GetLastError());
    if (_setmode(_fileno(stdin), _O_BINARY) == -1 || _setmode(_fileno(stdout), _O_BINARY) == -1)
        return fail("binary pipes", errno);
    size_t n = fread(input, 1, sizeof input, stdin);
    if (ferror(stdin) || n == 0 || n >= sizeof input) return fail("context", (int)n);
    input[n] = '\0';
    if (!SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32))
        return fail("SetDefaultDllDirectories", (int)GetLastError());
    HMODULE dll = LoadLibraryExW(argv[1], NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!dll) return fail("LoadLibraryExW", (int)GetLastError());
    FARPROC symbol = GetProcAddress(dll, "drl_invoke_v1");
    if (!symbol) return fail("missing drl_invoke_v1", (int)GetLastError());
    drl_entry_v1 invoke;
    memcpy(&invoke, &symbol, sizeof invoke);
    int count = invoke(event, input, output, sizeof output);
    if (count < 1 || count > (int)sizeof output) return fail("drl_invoke_v1 returned invalid length", count);
    if (!FreeLibrary(dll)) return fail("FreeLibrary", (int)GetLastError());
    if (fwrite(output, 1, count, stdout) != (size_t)count || fflush(stdout))
        return fail("response", errno);
    return 0;
}
