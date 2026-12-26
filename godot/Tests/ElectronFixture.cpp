// Electron/V8 binding, deliberately independent of the sample's Node-API.
// A second build advertises an incompatible ABI for the rejection case.
#include <node.h>
#include <windows.h>

using namespace v8;
using Call = FunctionCallbackInfo<Value>;

static Local<String> text(Isolate* vm, const char* value) {
    return String::NewFromUtf8(vm, value).ToLocalChecked();
}

#ifndef LIBRARY_ONLY
static void reply(const Call& args, const char* json) {
    auto vm = args.GetIsolate();
    args.GetReturnValue().Set(JSON::Parse(vm->GetCurrentContext(), text(vm, json)).ToLocalChecked());
}

static int field(const Call& args, const char* name) {
    auto vm = args.GetIsolate();
    auto context = vm->GetCurrentContext();
    return args[0].As<Object>()->Get(context, text(vm, name)).ToLocalChecked()->Int32Value(context).FromJust();
}

static void configure(const Call& args) {
    reply(args, R"([["var","visits",0],["define","stamp","set_flag|star_stamp"]])");
}

static void begin(const Call& args) {
    reply(args, R"([["set","visits",1],["run","stamp"],["gold",13]])");
}

static void shop(const Call& args) {
    switch (field(args, "gold")) {
    case 111: ExitProcess(42);
    case 112: Sleep(6000); break;
    case 113: reply(args, R"([["gold",1.25]])"); return;
    case 114: reply(args, R"([["hook","onDeath"]])"); return;
    case 115: args.GetReturnValue().Set(text(args.GetIsolate(), "wrong shape")); return;
    case 116: return; // undefined
    case 117: {
        auto pending = Promise::Resolver::New(args.GetIsolate()->GetCurrentContext()).ToLocalChecked();
        args.GetReturnValue().Set(pending->GetPromise());
        return;
    }
    }
    reply(args, R"([["set","visits",2],["gold",4]])");
}

static void boss(const Call& args) {
    auto vm = args.GetIsolate();
    if (field(args, "phaseTurn") == 2) {
        vm->ThrowException(Exception::Error(text(vm, "anvil turn test fault")));
        return;
    }
    reply(args, "[]");
}

#endif

static void temper(const Call& args) {
    if (args.Length() != 2 || !args[0]->IsInt32() || !args[1]->IsInt32()) {
        auto vm = args.GetIsolate();
        vm->ThrowException(Exception::TypeError(text(vm, "expected two integers")));
        return;
    }
    args.GetReturnValue().Set(args[0].As<Int32>()->Value() + args[1].As<Int32>()->Value());
}

static void echo(const Call& args) { args.GetReturnValue().Set(args[0]); }

NODE_MODULE_INIT() {
    auto vm = context->GetIsolate();
#ifdef LIBRARY_ONLY
    // A callable CommonJS export can also expose constants and methods.
    exports = Function::New(context, temper).ToLocalChecked();
    module.As<Object>()->Set(context, text(vm, "exports"), exports).Check();
#else
    (void)module;
#endif
    exports->Set(context, text(vm,"abi"), Integer::New(vm,NODE_MODULE_VERSION)).Check();
    NODE_SET_METHOD(exports, "temper", temper);
    NODE_SET_METHOD(exports, "echo", echo);
#ifndef LIBRARY_ONLY
    NODE_SET_METHOD(exports, "load", configure);
    NODE_SET_METHOD(exports, "onGameStart", begin);
    NODE_SET_METHOD(exports, "onItemBuy", shop);
    NODE_SET_METHOD(exports, "onBossTurn", boss);
#endif
}
