#include <string.h>
#include "drl_plugin.h"

/* A forge blessing. The campaign owns the flag and its save data. */
DRL_PLUGIN_V1 {
    const char *result;
    if (strcmp(event, "load") == 0) {
        result = "[[\"define\",\"oath\",\"set_flag|forge_oath\"],"
                 "[\"hook\",\"onGameStart\"],[\"hook\",\"onBossPhase\"]]";
    } else if (strcmp(event, "onGameStart") == 0) {
        result = "[[\"run\",\"oath\"],[\"gold\",5]]";
    } else if (strcmp(event, "onBossPhase") == 0) {
        result = "[[\"energy\",1]]";
    } else {
        return -1;
    }
    (void)context;
    int n = (int)strlen(result);
    if (n > capacity) return -2;
    memcpy(out, result, n);
    return n;
}
