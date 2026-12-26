using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using KeraLua;

namespace DragonRidge;

// Untrusted code runs inside a protected, short-lived Lua call. There is no
// managed callback for scripts to call and no cross-save interpreter state.
internal sealed class LuaMachine
{
    private const long Limit=4*1024*1024;
    private long _used;
    private readonly LuaAlloc _allocator;

    public LuaMachine() => _allocator=Allocate;

    // lua_Alloc receives a type tag in oldSize for a new allocation. Lua
    // requires NULL on allocation failure, and a shrink must always succeed.
    private IntPtr Allocate(IntPtr user,IntPtr pointer,nuint oldSize,nuint size)
    {
        long old=pointer==IntPtr.Zero ? 0 : (long)oldSize;
        if (size==0)
        {
            Marshal.FreeHGlobal(pointer);
            _used-=old;
            return IntPtr.Zero;
        }
        if (size>(nuint)(Limit-_used+old)) return IntPtr.Zero;
        IntPtr result;
        try
        {
            result=pointer==IntPtr.Zero ? Marshal.AllocHGlobal((int)size) : Marshal.ReAllocHGlobal(pointer,(nint)size);
        }
        catch (OutOfMemoryException)
        {
            // The native allocator boundary must return an error to lua_pcall.
            if ((long)size>old) return IntPtr.Zero;
            result=pointer;
        }
        _used+=(long)size-old;
        return result;
    }

    internal readonly record struct Entry(string Op,string Key,string Value);

    internal List<Entry> Run(string file,string source,string hook,Dictionary<string,object> context)
    {
        try
        {
            using var lua=new Lua(_allocator,IntPtr.Zero);
            lua.Encoding=Encoding.UTF8;
            lua.OpenLibs();
            void Check(LuaStatus status)
            {
                if (status==LuaStatus.OK) return;
                string detail=lua.Type(-1)==LuaType.String ? lua.ToString(-1,false) : status.ToString();
                if (detail.Length>640) detail=detail[..640]+"…";
                throw new InvalidDataException($"Lua {file} / {hook} ({status}): {detail}");
            }
            Check(lua.LoadBuffer(Host,"@drl","t"));
            lua.PushString(source);
            lua.PushString("@"+file);
            lua.PushString(hook);
            Push(lua,context);
            Check(lua.PCall(4,1,0));
            var list=new List<Entry>();
            string Read(int n)
            {
                lua.RawGetInteger(-1,n);
                string value=lua.ToString(-1,false);
                lua.Pop(1);
                return value;
            }
            int length=lua.RawLen(-1);
            for(int i=1;i<=length;i+=3) list.Add(new(Read(i),Read(i+1),Read(i+2)));
            return list;
        }
        finally
        {
            GC.KeepAlive(_allocator);
        }
    }

    private static void Push(Lua lua,Dictionary<string,object> values)
    {
        lua.NewTable();
        foreach (var (key,value) in values)
        {
            switch (value)
            {
                case string text: lua.PushString(text); break;
                case int number: lua.PushInteger(number); break;
                case bool flag: lua.PushBoolean(flag); break;
                case Dictionary<string,object> nested: Push(lua,nested); break;
                default: throw new InvalidOperationException($"Unsupported context field {key}.");
            }
            lua.SetField(-2,key);
        }
    }

    // The loader and hook live only in the trusted chunk's lexical scope.
    // Removing unsafe string methods also closes the (""):method() route.
    private static readonly byte[] Host=Encoding.UTF8.GetBytes("""
        local src, path, event, ctx = ...
        local names = {"onGameStart", "onBattleStart", "onBattleEnd", "onLevelUp", "onItemBuy",
            "onDeath", "onStoryNode", "onBossPhase", "onBossTurn", "onTurnStart"}
        local allowed, handlers, out = {}, {}, {}
        for _, name in ipairs(names) do allowed[name] = true end
        local function emit(op, key, val)
            assert(#out < 384, "more than 128 operations")
            out[#out+1], out[#out+2], out[#out+3] = op, key, val
        end
        local match, find=string.match, string.find
        local function id(value)
            assert(type(value) == "string" and #value <= 96 and match(value,"^[a-zA-Z0-9_-]+$"), "expected an identifier")
            return value
        end
        local function integer(value)
            assert(type(value) == "number" and math.tointeger(value) and math.abs(value+0.0) <= 1000000000, "expected a bounded integer")
            return tostring(math.tointeger(value))
        end
        local initializing = true
        local function register(name, callback)
            assert(initializing and allowed[name], "unknown or late hook")
            assert(type(callback) == "function" or type(callback) == "string", "expected function or function name")
            handlers[#handlers+1] = {name, callback}
        end
        local actions, vars = {}, {}
        local api = {on=register}
        function api.define(name, action)
            assert(initializing and not actions[id(name)], "duplicate or late action")
            assert(type(action)=="string" and #action<=4096 and not find(action,"%z"), "invalid action")
            actions[name]=true
            if event=="load" then emit("define",name,action) end
        end
        function api.var(name, initial)
            assert(initializing and not vars[id(name)], "duplicate or late variable")
            vars[name]=true
            local n=integer(initial)
            if event=="load" then emit("var",name,n) end
        end
        function api.set(name, n)
            assert(not initializing and vars[id(name)], "undeclared variable or early write")
            emit("set",name,integer(n))
            ctx.vars[name]=n
        end
        function api.run(name)
            assert(not initializing and actions[id(name)], "undefined or early action")
            emit("run",name,"")
        end
        function api.gold(n) assert(not initializing, "early gold") emit("gold","",integer(n)) end
        function api.heal(n) assert(not initializing, "early healing") emit("heal","",integer(n)) end
        function api.energy(n) assert(not initializing, "early energy") emit("energy","",integer(n)) end
        function api.intent(key)
            assert(not initializing and event=="onBossTurn", "intent needs onBossTurn")
            emit("intent",id(key),"")
        end

        -- Use literal searches only. Lua pattern matching executes in native
        -- code and is not metered by the VM instruction hook.
        local function literalFind(text, item, from, plain)
            assert(plain or not find(item,"[%^%$%(%)%%%.%[%]%*%+%-%?]"),"patterns disabled; use plain=true")
            return find(text,item,from,true)
        end
        local safeStrings={byte=string.byte, char=string.char, len=string.len, sub=string.sub, find=literalFind,
            upper=string.upper, lower=string.lower, reverse=string.reverse}
        local safeMath={abs=math.abs, floor=math.floor, ceil=math.ceil, min=math.min, max=math.max,
            sqrt=math.sqrt, fmod=math.fmod, tointeger=math.tointeger, pi=math.pi}
        local runtime={}
        function runtime.registerHook(a,b,c)
            if a==runtime then register(b,c) else register(a,b) end
        end
        function safeMath.random(...)
            assert(not initializing, "random needs an event")
            return math.random(...)
        end
        local env={assert=assert, error=error, ipairs=ipairs, pairs=pairs, next=next, select=select,
            tonumber=tonumber, tostring=tostring, type=type, math=safeMath, string=safeStrings,
            table={insert=table.insert, remove=table.remove, concat=table.concat},
            utf8={char=utf8.char,len=utf8.len,codepoint=utf8.codepoint,codes=utf8.codes,offset=utf8.offset},
            drl=api, registerHook=register, LuaRT=runtime, _VERSION=_VERSION}
        debug.setmetatable("", {__index=safeStrings})
        local chunk, err=load(src,path,"t",env)
        if not chunk then error(err,0) end
        debug.sethook(function() error("Lua instruction limit exceeded",0) end,"",100000)
        local result=chunk()
        assert(result==nil or type(result)=="table", "expected a hook table or nil")
        if result then for name,callback in pairs(result) do register(name,callback) end end
        for _,name in ipairs(names) do
            if env[name]~=nil then register(name,env[name]) end
        end
        if event~="load" then math.randomseed(ctx.seed,0) end
        initializing=false
        -- A named registration takes precedence over the same function
        -- discovered as a global. Distinct subscribers keep registration order.
        local seen={}
        for _,pair in ipairs(handlers) do
            local name,callback=pair[1],pair[2]
            local named=type(callback)=="string"
            if named then callback=env[callback] end
            assert(type(callback)=="function", "missing function for "..name)
            if not seen[name] then seen[name]={} end
            if not seen[name][callback] then
                seen[name][callback]=true
                if event=="load" then emit("hook",name,"")
                elseif name==event then
                    if named then callback(ctx.json,ctx) else callback(ctx) end
                end
            end
        end
        return out
        """);
}
