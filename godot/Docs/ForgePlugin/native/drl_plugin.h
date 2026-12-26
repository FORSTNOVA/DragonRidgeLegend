#ifndef DRL_PLUGIN_H
#define DRL_PLUGIN_H

/* Windows x64 ABI. event is "load" or a subscribed event name. context is
   NUL-terminated UTF-8 JSON. Write at most capacity bytes of JSON commands
   to out, returning the byte count (without a NUL), or a negative error.
   The host owns all pointers. No state survives between invocations. */
typedef int (__cdecl *drl_entry_v1)(const char *event, const char *context,
                                    char *out, int capacity);

#ifdef __cplusplus
#define DRL_EXPORT extern "C" __declspec(dllexport)
#else
#define DRL_EXPORT __declspec(dllexport)
#endif
#define DRL_PLUGIN_V1 DRL_EXPORT int __cdecl drl_invoke_v1(const char *event, \
    const char *context, char *out, int capacity)

#endif
