#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <string.h>
#include "drl_plugin.h"

#ifdef WRONG_ABI
__declspec(dllexport) void incompatible(void) {}
#else
/* Never distributed. The tests exercise real process termination, blocking
   and malformed responses without executing third-party plugin code. */
DRL_PLUGIN_V1 {
    const char *result;
    if (!strcmp(event, "load")) {
        result = "[[\"var\",\"calls\",0],[\"hook\",\"onGameStart\"],[\"hook\",\"onItemBuy\"]]";
    } else if (!strcmp(event, "onGameStart")) {
        result = "[[\"set\",\"calls\",1],[\"gold\",3]]";
    } else if (!strcmp(event, "onItemBuy")) {
        if (strstr(context, "\"gold\":111,")) ExitProcess(42);
        if (strstr(context, "\"gold\":112,")) Sleep(20000);
        if (strstr(context, "\"gold\":113,")) return capacity + 1;
        if (strstr(context, "\"gold\":114,")) return -5;
        if (strstr(context, "\"gold\":115,")) result = "[[\"set\",\"calls\",2],[\"set\",\"missing\",8]]";
        else if (strstr(context, "\"gold\":116,")) result = "not JSON";
        else if (strstr(context, "\"gold\":117,")) result = "[[\"gold\",1e12]]";
        else if (strstr(context, "\"gold\":118,")) result = "[[\"hook\",\"onDeath\"]]";
        else if (strstr(context, "\"gold\":119,")) result = "[[\"set\",\"calls\",2],[\"gold\",7]]";
        else return -9;
    } else return -8;
    int n = (int)strlen(result);
    if (n > capacity) return -2;
    memcpy(out, result, n);
    return n;
}
#endif
