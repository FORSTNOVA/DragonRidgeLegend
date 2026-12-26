// A Node-API addon with named game hooks. No Godot or DLL plugin ABI.
#include <node_api.h>

#define CHECK(expr) do { if ((expr) != napi_ok) { \
    napi_throw_error(env, nullptr, #expr); return nullptr; \
} } while (0)

// Each hook returns an array of game commands, e.g. [["gold", 7]].
static napi_value command(napi_env env, const char* op, int amount) {
    napi_value list, row, name, value;
    CHECK(napi_create_array_with_length(env, 1, &list));
    CHECK(napi_create_array_with_length(env, 2, &row));
    CHECK(napi_create_string_utf8(env, op, NAPI_AUTO_LENGTH, &name));
    CHECK(napi_create_int32(env, amount, &value));
    CHECK(napi_set_element(env, row, 0, name));
    CHECK(napi_set_element(env, row, 1, value));
    CHECK(napi_set_element(env, list, 0, row));
    return list;
}

static napi_value welcome(napi_env env, napi_callback_info) {
    return command(env, "gold", 7);
}

static napi_value heat(napi_env env, napi_callback_info info) {
    size_t argc = 1;
    napi_value ctx, value;
    int32_t phase;
    CHECK(napi_get_cb_info(env, info, &argc, &ctx, nullptr, nullptr));
    if (argc != 1) {
        napi_throw_type_error(env, nullptr, "Expected one boss context");
        return nullptr;
    }
    CHECK(napi_get_named_property(env, ctx, "phase", &value));
    CHECK(napi_get_value_int32(env, value, &phase));
    return command(env, "energy", 3 * phase);
}

NAPI_MODULE_INIT() {
    const napi_property_descriptor hooks[] = {
        {"onGameStart", nullptr, welcome, nullptr, nullptr, nullptr, napi_default, nullptr},
        {"onBossPhase", nullptr, heat, nullptr, nullptr, nullptr, napi_default, nullptr}
    };
    CHECK(napi_define_properties(env, exports, 2, hooks));
    return exports;
}
