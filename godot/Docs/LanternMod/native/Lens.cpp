// Windows x64 Node-API example. A native Lens persists in its own process.
// charge(n, done) schedules an error-first callback. charge(n) returns a
// Promise. The two named hooks illustrate both forms for nativePlugins.
#include <node_api.h>
#include <cmath>
#include <memory>

#define CHECK(expr) do { if ((expr) != napi_ok) { \
    napi_throw_error(env, nullptr, #expr); return nullptr; \
} } while (0)

struct Lens { int light; };

static napi_value create(napi_env env, napi_callback_info info) {
    napi_value self, ctor;
    CHECK(napi_get_new_target(env,info,&ctor));
    if (ctor == nullptr) {
        napi_throw_type_error(env,nullptr,"Use new Lens()");
        return nullptr;
    }
    CHECK(napi_get_cb_info(env,info,nullptr,nullptr,&self,nullptr));
    auto lens=std::make_unique<Lens>();
    CHECK(napi_wrap(env,self,lens.get(),[](napi_env,void* data,void*){
        delete static_cast<Lens*>(data);
    },nullptr,nullptr));
    lens.release();
    return self;
}

static napi_value read(napi_env env,napi_callback_info info) {
    size_t count=1;
    napi_value self,arg,number;
    void* ptr;
    CHECK(napi_get_cb_info(env,info,&count,&arg,&self,nullptr));
    CHECK(napi_unwrap(env,count==1 ? arg : self,&ptr));
    CHECK(napi_create_int32(env,static_cast<Lens*>(ptr)->light,&number));
    return number;
}

static napi_value record(napi_env env,napi_callback_info info) {
    size_t count=1;
    napi_value self,arg;
    void* ptr;
    double level;
    CHECK(napi_get_cb_info(env,info,&count,&arg,&self,nullptr));
    if (count!=1 || napi_get_value_double(env,arg,&level)!=napi_ok ||
        !(level>=0 && level<=10000 && std::floor(level)==level)) {
        napi_throw_range_error(env,nullptr,"Expected an integer reading from 0 to 10000");
        return nullptr;
    }
    CHECK(napi_unwrap(env,self,&ptr));
    static_cast<Lens*>(ptr)->light=static_cast<int>(level);
    return arg;
}

struct Job {
    napi_env env;
    napi_async_work work{};
    napi_ref done{};
    napi_deferred promise{};
    int level{};
    int result{};
    bool hook{};
    ~Job() {
        if (done) napi_delete_reference(env,done);
        if (work) napi_delete_async_work(env,work);
    }
};

static void compute(napi_env,void* data) {
    // The worker never touches the JS heap.
    auto job=static_cast<Job*>(data);
    job->result=job->level*2;
}

static napi_value deliver(napi_env env,Job& job,napi_status status) {
    napi_value error,value;
    bool failed=status!=napi_ok || job.level<0;
    if (failed) {
        napi_value text;
        CHECK(napi_create_string_utf8(env,status!=napi_ok ? "charge interrupted" : "negative charge",NAPI_AUTO_LENGTH,&text));
        CHECK(napi_create_error(env,nullptr,text,&error));
        CHECK(napi_get_undefined(env,&value));
    } else {
        CHECK(napi_get_null(env,&error));
        CHECK(napi_create_int32(env,job.result,&value));
        if (job.hook) {
            napi_value command,op;
            CHECK(napi_create_array_with_length(env,2,&command));
            CHECK(napi_create_string_utf8(env,"gold",NAPI_AUTO_LENGTH,&op));
            CHECK(napi_set_element(env,command,0,op));
            CHECK(napi_set_element(env,command,1,value));
            CHECK(napi_create_array_with_length(env,1,&value));
            CHECK(napi_set_element(env,value,0,command));
        }
    }
    if (job.done) {
        napi_value fn,receiver,args[2]={error,value};
        CHECK(napi_get_reference_value(env,job.done,&fn));
        CHECK(napi_get_undefined(env,&receiver));
        CHECK(napi_call_function(env,receiver,fn,failed ? 1 : 2,args,nullptr));
    } else if (failed) {
        CHECK(napi_reject_deferred(env,job.promise,error));
    } else {
        CHECK(napi_resolve_deferred(env,job.promise,value));
    }
    return value;
}

static void complete(napi_env env,napi_status status,void* data) {
    std::unique_ptr<Job> job(static_cast<Job*>(data));
    deliver(env,*job,status);
}

static napi_value queue(napi_env env,napi_callback_info info,bool hook) {
    size_t count=2;
    napi_value args[2],name,result,number;
    CHECK(napi_get_cb_info(env,info,&count,args,nullptr,nullptr));
    if (!count) {
        napi_throw_type_error(env,nullptr,"Missing charge input");
        return nullptr;
    }
    if (hook) { CHECK(napi_get_named_property(env,args[0],"level",&number)); }
    else number=args[0];
    double input;
    CHECK(napi_get_value_double(env,number,&input));
    if (!(input>=-5000 && input<=5000 && std::floor(input)==input)) {
        napi_throw_range_error(env,nullptr,"Expected a signed integer charge up to 5000");
        return nullptr;
    }
    auto job=std::make_unique<Job>();
    job->env=env;
    job->level=static_cast<int>(input);
    job->hook=hook;
    if (count==2) {
        napi_valuetype type;
        CHECK(napi_typeof(env,args[1],&type));
        if (type!=napi_function) {
            napi_throw_type_error(env,nullptr,"Expected a callback");
            return nullptr;
        }
        CHECK(napi_create_reference(env,args[1],1,&job->done));
        CHECK(napi_get_undefined(env,&result));
    } else CHECK(napi_create_promise(env,&job->promise,&result));
    CHECK(napi_create_string_utf8(env,"lantern.charge",NAPI_AUTO_LENGTH,&name));
    CHECK(napi_create_async_work(env,nullptr,name,compute,complete,job.get(),&job->work));
    CHECK(napi_queue_async_work(env,job->work));
    job.release();
    return result;
}

static napi_value charge(napi_env env,napi_callback_info info) { return queue(env,info,false); }
static napi_value reward(napi_env env,napi_callback_info info) { return queue(env,info,true); }

NAPI_MODULE_INIT() {
    const napi_property_descriptor methods[]={
        {"read",nullptr,read,nullptr,nullptr,nullptr,napi_default,nullptr},
        {"record",nullptr,record,nullptr,nullptr,nullptr,napi_default,nullptr},
        {"light",nullptr,nullptr,read,record,nullptr,napi_enumerable,nullptr}
    };
    napi_value ctor;
    CHECK(napi_define_class(env,"Lens",NAPI_AUTO_LENGTH,create,nullptr,3,methods,&ctor));
    CHECK(napi_set_named_property(env,exports,"Lens",ctor));
    const napi_property_descriptor functions[]={
        {"charge",nullptr,charge,nullptr,nullptr,nullptr,napi_default,nullptr},
        {"readLens",nullptr,read,nullptr,nullptr,nullptr,napi_default,nullptr},
        {"onGameStart",nullptr,reward,nullptr,nullptr,nullptr,napi_default,nullptr},
        {"onItemBuy",nullptr,reward,nullptr,nullptr,nullptr,napi_default,nullptr}
    };
    CHECK(napi_define_properties(env,exports,4,functions));
    return exports;
}
