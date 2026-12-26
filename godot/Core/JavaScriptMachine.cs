using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Acornima.Ast;
using Jint;

namespace DragonRidge;

// Cache syntax only. Each event gets a fresh realm with no CLR objects,
// file/module loader or shared globals. The only results are JSON commands.
internal sealed class JavaScriptMachine
{
    private static readonly TimeSpan RegexTime=TimeSpan.FromMilliseconds(40);
    private static readonly Prepared<Script> Bootstrap=Engine.PrepareScript(Host,"drl.js",true);
    private readonly Prepared<Script> _script;

    internal JavaScriptMachine(ScriptSource file)
    {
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
        // Events are synchronous. An async function would silently convert
        // thrown errors into rejected promises after the campaign moved on.
        var pending=new Stack<Node>();
        pending.Push(_script.Program!);
        while (pending.TryPop(out var node))
        {
            if (node is ImportExpression or IFunction { Async:true } or IFunction { Generator:true })
                throw new InvalidDataException("JavaScript requires synchronous, non-generator functions and no imports.");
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
                    .LimitRecursion(48).MaxArraySize(65536).TimeoutInterval(TimeSpan.FromMilliseconds(500))
                    .RegexTimeoutInterval(RegexTime);
                o.Constraints.MaxExecutionStackCount=128;
                o.AgentCanSuspend=false;
            });
            var setup=engine.Evaluate(Bootstrap);
            string json=hook=="load" ? "{}" : (string)context["json"];
            var finish=engine.Invoke(setup,new object[]{hook,json,JsonSerializer.Serialize(ScriptEntry.Events)});
            engine.Execute(_script);
            string result=engine.Invoke(finish).AsString();
            return ScriptEntry.Decode(Encoding.UTF8.GetBytes(result));
        }
        catch (Exception error) when (error is JintException or TimeoutException)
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
        ((event, json, names) => {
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
            for (const key of ["Date","Temporal","Intl","Atomics","SharedArrayBuffer","Promise","WeakRef","FinalizationRegistry"]) {
                delete globalThis[key];
            }
            Math.random=()=>{
                check(!init,"random needs an event");
                seed=(1664525*seed+1013904223)>>>0;
                return seed/4294967296;
            };
            Object.freeze(Math);
            Object.assign(globalThis,{drl:api,registerHook:register,JSRT:Object.freeze({registerHook:register}),module,exports});
            return () => {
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
                        if (named) fn(json,ctx); else fn(ctx);
                    }
                }
                return stringify(commands);
            };
        })
        """;
}
