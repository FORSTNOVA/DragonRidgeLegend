using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Acornima.Ast;
using Jint;

namespace DragonRidge;

// Cache syntax only. Each event gets a fresh realm with no CLR objects,
// filesystem access or shared globals. Only declared .node aliases can be
// imported, and the only results applied to the game are validated commands.
internal sealed class JavaScriptMachine
{
    private static readonly TimeSpan RegexTime=TimeSpan.FromMilliseconds(40);
    private static readonly Prepared<Script> Bootstrap=Engine.PrepareScript(Host,"drl.js",true);
    private readonly Prepared<Script> _script;

    private readonly Dictionary<string,NodeLibrary> _imports;
    private readonly string _exports;

    internal JavaScriptMachine(ScriptSource file,Dictionary<string,NodeLibrary> libraries)
    {
        string package=file.Id[..(file.Id.IndexOf('/')+1)];
        _imports=libraries.Where(p=>p.Key.StartsWith(package,StringComparison.Ordinal))
            .ToDictionary(p=>p.Value.Plugin.ImportName!,p=>p.Value,StringComparer.Ordinal);
        _exports=JsonSerializer.Serialize(_imports.ToDictionary(p=>p.Key,p=>new
        {
            api=p.Value.Exports, persistent=p.Value.Plugin.Persistent, page=p.Value.Plugin.Identity.IsPage
        }));
        try
        {
            _script=Engine.PrepareScript(file.Code,file.Id,true,new ScriptPreparationOptions
            {
                ParsingOptions=new ScriptParsingOptions { RegexTimeout=RegexTime, Tolerant=false }
            });
        }
        catch (JintException error)
        {
            throw new InvalidDataException($"JavaScript syntax: {error.GetBaseException().Message}",error);
        }
        // Only scripts with a native library or page have a Promise-aware event boundary.
        var pending=new Stack<Node>();
        pending.Push(_script.Program!);
        while (pending.TryPop(out var node))
        {
            if (node is ImportExpression or IFunction { Generator:true } || _imports.Count==0 && node is IFunction { Async:true })
                throw new InvalidDataException("JavaScript without a bridge requires synchronous functions. Generators and dynamic imports are disabled.");
            foreach (var child in node.ChildNodes) pending.Push(child);
        }
    }

    internal List<ScriptEntry> Run(string hook,Dictionary<string,object> context)
    {
        try
        {
            using var engine=new Engine(o=>
            {
                o.Strict().DisableStringCompilation().MaxStatements(80000).LimitMemory(8*1024*1024)
                    .LimitRecursion(48).MaxArraySize(65536).TimeoutInterval(TimeSpan.FromMilliseconds(_imports.Count==0 ? 500 : 6500))
                    .RegexTimeoutInterval(RegexTime);
                o.Constraints.MaxExecutionStackCount=128;
                o.AgentCanSuspend=false;
            });
            var rejected=new Dictionary<object,PromiseRejectionTrackerEventArgs>();
            if (_imports.Count!=0)
            {
                engine.Advanced.PromiseRejectionTracker+=(_,args)=>
                {
                    if (args.Operation==Jint.Native.Promise.PromiseRejectionOperation.Reject)
                        rejected[args.Promise]=args;
                    else rejected.Remove(args.Promise);
                };
            }
            var setup=engine.Evaluate(Bootstrap);
            string json=hook=="load" ? "{}" : (string)context["json"];
            int calls=0;
            string Call(string alias,string method,string payload)
            {
                if (++calls>32) throw new InvalidDataException("More than 32 bridge operations in one script event.");
                return _imports[alias].Plugin.Call(method,payload);
            }
            var pending=new Dictionary<string,(SessionWorker Worker,string Source)>();
            void Track(string alias,string method,string ticket)
            {
                var plugin=_imports[alias].Plugin;
                pending.Add(ticket,(plugin.Worker,$"{plugin.Identity.Id} / {method}"));
            }
            var finish=engine.Invoke(setup,new object[]{hook,json,JsonSerializer.Serialize(ScriptEntry.Events),
                _exports,(Func<string,string,string,string>)Call,(Action<string,string,string>)Track});
            engine.Execute(_script);
            engine.Invoke(finish,"start");
            if (_imports.Count!=0)
            {
                // Drain all runnable jobs before waiting on native I/O. Resuming
                // a later callback can be what releases an earlier request.
                engine.Advanced.ProcessTasks();
                while (pending.Count!=0)
                {
                    engine.Invoke(finish,"checkpoint");
                    string ticket=SessionWorker.Next(pending);
                    pending.Remove(ticket);
                    engine.Invoke(finish,ticket);
                    engine.Advanced.ProcessTasks();
                }
                engine.Invoke(finish,"settle").UnwrapIfPromise(TimeSpan.FromMilliseconds(250));
            }
            if (rejected.Count>0)
                throw new InvalidDataException("Unhandled promise rejection: "+rejected.Values.First().Value);
            // Include commands emitted by continuations drained by Jint.
            string result=engine.Invoke(finish,"snapshot").AsString();
            return ScriptEntry.Decode(Encoding.UTF8.GetBytes(result));
        }
        catch (Exception error) when (error is JintException or TimeoutException or Jint.Runtime.PromiseRejectedException)
        {
            string detail=error.Message;
            if (detail.Length>640) detail=detail[..640]+"…";
            if (error is Jint.Runtime.JavaScriptException js && js.Location.Start.Line>0)
            {
                var location=js.Location;
                detail=$"{location.SourceFile}:{location.Start.Line}:{location.Start.Column+1} {detail}";
            }
            throw new InvalidDataException($"{error.GetType().Name}: {detail}",error);
        }
    }

    private const string Host="""
        ((event, json, names, libraries, invoke, track) => {
            const ctx=JSON.parse(json), allowed=JSON.parse(names), handlers=[], commands=[];
            const actions=new Set(), vars=new Set(), exports=Object.create(null), module={exports};
            const stringify=JSON.stringify, integer=Number.isInteger;
            let init=true, seed=ctx.seed;
            function check(ok, reason) { if (!ok) throw new Error(reason); }
            function emit(...args) {
                check(commands.length<128, "more than 128 operations");
                commands.push(args);
            }
            function number(n) {
                check(integer(n) && n>=-1000000000 && n<=1000000000, "expected a bounded integer");
                return n;
            }
            function register(name, fn) {
                check(init && allowed.includes(name), "unknown or late hook "+name);
                check(typeof fn==="function" || typeof fn==="string", "expected function or function name");
                handlers.push([name, fn]);
            }
            function write(...args) {
                check(!init, "early command");
                emit(...args);
            }
            // A selected element stays the same DOM node even if its id changes
            // or another element takes its place. The table belongs to this
            // document and script event, in a separate Chromium world.
            function pageDocument(call) {
                const ids=new WeakMap(), nodes=new Map();
                let first=true;
                function run(op,index,key,...args) {
                    const value=call(first,op,index,key,...args);
                    first=false;
                    return value;
                }
                function select(index,key,...args) {
                    return element(run("select",index,key,...args));
                }
                function selectors(ref,index) {
                    ref.querySelector=s=>select(index,"querySelector",s);
                    ref.querySelectorAll=s=>run("all",index,"querySelectorAll",s).map(element);
                }
                function element(index) {
                    if (index===null) return null;
                    if (nodes.has(index)) return nodes.get(index);
                    const ref=Object.create(null);
                    nodes.set(index,ref);
                    ids.set(ref,index);
                    selectors(ref,index);
                    for (const key of ["id","textContent","innerText","innerHTML","value","className","hidden","disabled","checked"]) {
                        Object.defineProperty(ref,key,{
                            get:()=>run("read",index,key),
                            set:value=>run("write",index,key,value)
                        });
                    }
                    for (const key of ["tagName","isConnected","childElementCount"])
                        Object.defineProperty(ref,key,{get:()=>run("read",index,key)});
                    for (const key of ["click","focus","blur","remove","getAttribute","hasAttribute","setAttribute","removeAttribute"])
                        ref[key]=(...args)=>run("call",index,key,...args);
                    for (const key of ["appendChild","removeChild"]) {
                        ref[key]=child=>{
                            check(ids.has(child),"expected an element from this document");
                            run("child",index,key,ids.get(child));
                            return child;
                        };
                    }
                    ref.getBoundingClientRect=()=>run("rect",index,"getBoundingClientRect");
                    const classes=Object.create(null);
                    for (const key of ["contains","add","remove","toggle","replace"])
                        classes[key]=(...args)=>run("class",index,key,...args);
                    ref.classList=Object.freeze(classes);
                    return Object.freeze(ref);
                }
                const doc={
                    get title(){return run("read",0,"title");},
                    set title(value){run("write",0,"title",value);},
                    get readyState(){return run("read",0,"readyState");},
                    get body(){return element(run("node",0,"body"));},
                    get head(){return element(run("node",0,"head"));},
                    get documentElement(){return element(run("node",0,"documentElement"));},
                    createElement:name=>select(0,"createElement",name),
                    getElementById:id=>select(0,"getElementById",id)
                };
                selectors(doc,0);
                return Object.freeze(doc);
            }
            // Only packages that declare approved imports get a bridge.
            // Keep native references out of script-visible values and saves.
            const tasks=[], pending=new Map(), asyncMode=libraries!=="{}";
            let failure;
            function supervise(value) {
                // Hook and callback failures are terminal. The script can
                // handle ordinary native Promise rejections with .catch().
                const task=Promise.resolve(value);
                task.catch(error=>{if (!failure) failure={error};});
                tasks.push(task);
            }
            if (asyncMode) {
                const modules=Object.create(null), descriptors=JSON.parse(libraries);
                const refs=new WeakMap();
                const parse=JSON.parse, own=Object.hasOwn;
                for (const [alias, spec] of Object.entries(descriptors)) {
                    const local=new Map();
                    function id(obj) {
                        check(refs.has(obj) && refs.get(obj).alias===alias,"foreign or invalid object handle");
                        return refs.get(obj).key;
                    }
                    function toWire(_, v) {
                        if (refs.has(v)) return {$drlHandle:id(v)};
                        if (v instanceof Uint8Array) return {$drlBytes:Array.from(v)};
                        if (v && typeof v==="object") {
                            check(!own(v,"$drlBytes"),"reserved addon byte tag");
                            check(!own(v,"$drlHandle"),"reserved addon handle tag");
                        }
                        check(v===null || ["object","string","boolean"].includes(typeof v) ||
                            Number.isFinite(v),"expected JSON arguments for "+alias);
                        return v;
                    }
                    function revive(_,v) {
                        if (!v || typeof v!=="object") return v;
                        if (own(v,"$drlBytes")) return new Uint8Array(v.$drlBytes);
                        if (!own(v,"$drlHandle")) return v;
                        const key=v.$drlHandle;
                        if (local.has(key)) return local.get(key);
                        const object=Object.create(null);
                        refs.set(object,{key,alias});
                        for (const method of v.methods) object[method]=wrap(method,key);
                        for (const [name,field] of v.properties) {
                            const descriptor={enumerable:field.enumerable};
                            if (field.read) descriptor.get=()=>valueOf(name,send("read",key,name,[]));
                            if (field.write) descriptor.set=value=>send("write",key,name,[value]);
                            Object.defineProperty(object,name,descriptor);
                        }
                        if (!spec.page && !own(object,"$async"))
                            Object.defineProperty(object,"$async",{value:deferred(object,v.methods)});
                        if (spec.page) {
                            const load=object.loadFile, run=object.executeJavaScript, dom=object.accessDocument;
                            delete object.executeJavaScript;
                            delete object.accessDocument;
                            Object.defineProperty(object,"id",{get:object.getId});
                            delete object.getId;
                            let generation=0;
                            const documentFor=id=>pageDocument((...args)=>{
                                check(id===generation,"Document was replaced");
                                return dom(...args);
                            });
                            let doc=documentFor(generation);
                            object.loadFile=async file=>{
                                const result=await load(file);
                                doc=documentFor(++generation);
                                return result;
                            };
                            object.webContents=Object.freeze({
                                executeJavaScript:async source=>run(source),
                                isDestroyed:object.isDestroyed
                            });
                            Object.defineProperty(object,"document",{get:()=>doc});
                        }
                        local.set(key,Object.freeze(object));
                        return object;
                    }
                    let first=true;
                    function send(op,receiver,name,args) {
                        check(!spec.persistent || ctx.preview!==true,"skip stateful operations in a preview");
                        const body=stringify({op,receiver,name,args,first},toWire);
                        first=false;
                        return parse(invoke(alias,name,body),revive);
                    }
                    function deferred(object,methods) {
                        const later=Object.create(null);
                        for (const name of methods)
                            later[name]=(...args)=>Promise.resolve().then(()=>object[name](...args));
                        return Object.freeze(later);
                    }
                    function collect(name,ticket) {
                        track(alias,name,ticket);
                        return new Promise(resolve=>{
                            pending.set(ticket,()=>resolve(send("collect","",name,[ticket])));
                        });
                    }
                    function valueOf(name,[kind,value]) {
                        if (kind==="pending") {
                            // A transport failure always aborts the event, even
                            // if the script discards its Promise. The script
                            // can handle an ordinary native rejection itself.
                            const reply=collect(name,value);
                            supervise(reply);
                            return reply.then(result=>valueOf(name,result));
                        }
                        if (kind==="reject") {
                            const error=new Error(value);
                            if (spec.page) throw error;
                            return Promise.reject(error);
                        }
                        if (kind==="resolve" && !spec.page) return Promise.resolve(value);
                        return value;
                    }
                    function wrap(name,receiver="") {
                        return function(...args) {
                            if (new.target) return send("construct",receiver,name,args);
                            if (typeof args[args.length-1]!=="function")
                                return valueOf(name,send("call",receiver,name,args));
                            check(!spec.page,"BrowserWindow does not accept a native callback");
                            const cb=args.pop(), started=send("callback",receiver,name,args);
                            const resultReady=spec.persistent ? collect(name,started[1]) : Promise.resolve(started);
                            const work=resultReady.then(result=>{
                                if (own(result,"error")) return cb(new Error(result.error));
                                return cb(null,...result.values);
                            });
                            supervise(work);
                        };
                    }
                    const api=spec.api, target=api.callable ? wrap("") : Object.create(null);
                    for (const method of api.methods) Object.defineProperty(target,method,{value:wrap(method),enumerable:true});
                    if (spec.page) {
                        for (const method of ["getAllWindows","fromId","getFocusedWindow"])
                            target.BrowserWindow[method]=wrap(method);
                        Object.freeze(target.BrowserWindow);
                    }
                    for (const [key,value] of Object.entries(api.values))
                        Object.defineProperty(target,key,{value:parse(stringify(value),revive),enumerable:true});
                    if (!spec.page && !own(target,"$async"))
                        Object.defineProperty(target,"$async",{value:deferred(target,api.methods)});
                    if (spec.persistent) {
                        Object.defineProperties(target,{
                            $keep:{value:(key,obj)=>send("keep",id(obj),key,[])},
                            $get:{value:key=>send("get","",key,[])},
                            $has:{value:key=>send("has","",key,[])},
                            $release:{value:obj=>send("release",id(obj),"",[])}
                        });
                    }
                    modules[alias]=Object.freeze(target);
                }
                globalThis.require=name=>{
                    check(typeof name==="string" && own(modules,name),"undeclared nodeModules alias "+name);
                    return modules[name];
                };
            }
            const api=Object.freeze({
                on: register,
                define(name, text) {
                    check(init && !actions.has(name), "duplicate or late action");
                    actions.add(name);
                    if (event==="load") emit("define", name, text);
                },
                var(name, n) {
                    check(init && !vars.has(name), "duplicate or late variable");
                    vars.add(name);
                    if (event==="load") emit("var", name, number(n));
                },
                set(name, n) {
                    check(vars.has(name), "undeclared variable");
                    write("set", name, number(n));
                    ctx.vars[name]=n;
                },
                run(name) {
                    check(actions.has(name), "undefined action");
                    write("run", name);
                },
                gold(n) { write("gold", number(n)); },
                heal(n) { write("heal", number(n)); },
                energy(n) { write("energy", number(n)); },
                intent(name) { write("intent", name); }
            });
            for (const key of ["Date","Temporal","Intl","Atomics","SharedArrayBuffer","WeakRef","FinalizationRegistry"]) {
                delete globalThis[key];
            }
            if (!asyncMode) delete globalThis.Promise;
            Math.random=()=>{
                check(!init,"random needs an event");
                seed=(1664525*seed+1013904223)>>>0;
                return seed/4294967296;
            };
            Object.freeze(Math);
            Object.assign(globalThis,{drl:api,registerHook:register,JSRT:Object.freeze({registerHook:register}),module,exports});
            return step => {
                // Even a nested callback may fail while a sibling is waiting
                // for its signal. Report the first failure before another wait.
                if (failure) throw failure.error;
                if (step==="checkpoint") return;
                if (step==="settle") return Promise.all(tasks);
                if (step==="snapshot") return stringify(commands);
                if (step!=="start") {
                    const resume=pending.get(step);
                    pending.delete(step);
                    resume();
                    return;
                }
                check(module.exports!==null && typeof module.exports==="object" && !Array.isArray(module.exports),
                    "expected an exported hook table");
                for (const [name,fn] of Object.entries(module.exports)) register(name,fn);
                for (const name of allowed) if (Object.hasOwn(globalThis,name)) register(name,globalThis[name]);
                init=false;
                ctx.json=json;
                const seen=new Map();
                for (const [name,ref] of handlers) {
                    const named=typeof ref==="string", fn=named ? globalThis[ref] : ref;
                    check(typeof fn==="function", "missing function for "+name);
                    if (!seen.has(name)) seen.set(name,new Set());
                    if (seen.get(name).has(fn)) continue;
                    seen.get(name).add(fn);
                    if (event==="load") emit("hook", name);
                    else if (name===event) {
                        const value=named ? fn(json,ctx) : fn(ctx);
                        if (asyncMode && value && typeof value.then==="function") supervise(value);
                    }
                }
            };
        })
        """;
}
