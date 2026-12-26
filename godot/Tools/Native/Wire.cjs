'use strict';

// Both Electron entry points use the same wire format. References and labels
// live in exactly one process, for one approved module or set of local pages.
const wire = (() => {
    const crypto = require('node:crypto');
    const net = require('node:net');
    const refs = new Map();
    const names = new Map();
    const ids = new WeakMap();
    const tags = ['$drlBytes', '$drlHandle'];
    const keys = new Set(['constructor','prototype','__proto__','toJSON','then']);
    const limit = 65536;

    function diagnostic(error) {
        const {electron, modules, napi} = process.versions;
        const reason = String(error).replace(/[\r\n]+/g, ' ').slice(0,2048);
        return 'Electron ' + electron + ' (ABI ' + modules + ', Node-API ' + napi + ') ' + reason;
    }

    function reference(id) {
        if (!refs.has(id)) throw new Error('Unknown or released object handle');
        return refs.get(id);
    }

    function fromWire(_,v) {
        if (!v || typeof v !== 'object') return v;
        if (Object.hasOwn(v,'$drlBytes')) {
            const bytes = v.$drlBytes;
            if (Object.keys(v).length !== 1 || !Array.isArray(bytes) ||
                !bytes.every(n => Number.isInteger(n) && n >= 0 && n <= 255))
                throw new TypeError('Invalid addon byte array');
            return Buffer.from(bytes);
        }
        if (Object.hasOwn(v,'$drlHandle')) {
            if (Object.keys(v).length !== 1) throw new TypeError('Invalid object handle');
            return reference(v.$drlHandle).value;
        }
        return v;
    }

    // Inspect descriptors without invoking getters. Data-only JSON objects
    // still travel by value. A native accessor must run on its original owner.
    function members(value) {
        const base=Object.getPrototypeOf(value);
        let instance=base!==null && base!==Object.prototype;
        const methods=new Set(), properties=new Map();
        for (let proto=value; proto && proto!==Object.prototype && proto!==Function.prototype; proto=Object.getPrototypeOf(proto)) {
            for (const key of Object.getOwnPropertyNames(proto)) {
                if (keys.has(key) || methods.has(key) || properties.has(key)) continue;
                const desc=Object.getOwnPropertyDescriptor(proto,key);
                if (typeof desc.value==='function') {
                    methods.add(key);
                    continue;
                }
                const data=Object.hasOwn(desc,'value');
                if (!data) instance=true;
                properties.set(key,{
                    read:data || typeof desc.get==='function',
                    write:data ? desc.writable : typeof desc.set==='function',
                    enumerable:desc.enumerable
                });
            }
        }
        return instance || methods.size ? {methods,properties} : null;
    }

    function describe(api) {
        const callable = typeof api === 'function';
        const functions = [];
        const values = Object.create(null);
        for (const key of Object.getOwnPropertyNames(api)) {
            if (callable && ['length','name','prototype','caller','arguments'].includes(key)) continue;
            const descriptor = Object.getOwnPropertyDescriptor(api,key);
            if (typeof descriptor.value === 'function') functions.push(key);
            else if (descriptor.enumerable && Object.hasOwn(descriptor,'value')) values[key] = descriptor.value;
        }
        if (!callable && !functions.length && !Object.keys(values).length)
            throw new TypeError('No exported methods or JSON constants');
        return {callable, methods:functions, values};
    }

    function handle(value, members) {
        if (!ids.has(value)) {
            if (refs.size >= 64) throw new RangeError('Maximum 64 live object handles');
            const id = crypto.randomUUID();
            refs.set(id,{value,members});
            ids.set(value,id);
        }
        const id = ids.get(value);
        const layout=reference(id).members;
        return {$drlHandle:id,methods:[...layout.methods],properties:[...layout.properties]};
    }

    function encode(result, stateful, hook = false) {
        const json = JSON.stringify(result,function(key,value) {
            if (!hook && this[key] instanceof Uint8Array) return {$drlBytes:Array.from(this[key])};
            if (value && typeof value === 'object' && tags.some(tag=>Object.hasOwn(value,tag)))
                throw new TypeError('Reserved addon tag');
            if (typeof value === 'undefined' || typeof value === 'function' || typeof value === 'symbol' ||
                typeof value === 'number' && !Number.isFinite(value) || value && typeof value.then === 'function')
                throw new TypeError('Expected JSON data from the addon');
            if (stateful && value && typeof value === 'object' && !Array.isArray(value)) {
                const layout=members(value);
                if (layout) return handle(value,layout);
            }
            return value;
        });
        if (Buffer.byteLength(json)>limit) throw new RangeError('Addon response exceeds 64 KiB');
        return json;
    }

    // Node-API's callback ABI does not describe function arity. Only an
    // explicitly declared callback hook or a final JS function selects it.
    function callback(fn,receiver,args) {
        return new Promise((resolve,reject)=>{
            let called=false;
            const done=(error,...values)=>{
                if (called) {
                    reject(new Error('Native callback completed more than once'));
                    return;
                }
                called=true;
                if (error != null) {
                    const reason=String(error);
                    setImmediate(()=>resolve({error:reason}));
                } else setImmediate(()=>resolve({values}));
            };
            const result=Reflect.apply(fn,receiver,[...args,done]);
            if (result && typeof result.then === 'function')
                reject(new TypeError('Use either a callback or a Promise for a native call'));
        });
    }

    // Start the operation before acknowledging it. Another call in the same
    // script can signal this callback or resolve its Promise before collection.
    const pending=new Map();
    let notices;
    function begin(task) {
        const ticket=crypto.randomUUID();
        const result=task.then(value=>({value}),error=>({error}));
        pending.set(ticket,result);
        result.then(()=>{
            if (pending.has(ticket)) notices.write(ticket,'ascii');
        });
        return ['pending',ticket];
    }

    async function settle(task) {
        let value;
        try { value=await task; }
        catch (error) { return ['reject',diagnostic(error)]; }
        return value===undefined ? ['resolve'] : ['resolve',value];
    }

    function returned(out,concurrent) {
        if (!out || typeof out.then!=='function')
            return out===undefined ? ['return'] : ['return',out];
        const task=settle(out);
        return concurrent ? begin(task) : task;
    }

    async function invoke(api,message,stateful,concurrent=false) {
        const {op,receiver,name,args} = message;
        // An aborted event's completions must never run in the next realm.
        if (message.first) pending.clear();
        if (op==='collect') {
            const [ticket]=args;
            if (!pending.has(ticket)) throw new Error('Unknown or completed asynchronous operation');
            const task=pending.get(ticket);
            pending.delete(ticket);
            const result=await task;
            if (Object.hasOwn(result,'error')) throw result.error;
            return result.value;
        }
        if (['keep','get','has','release'].includes(op)) {
            if (!stateful) throw new Error('Object handles require session: true');
            if (op === 'release') {
                const entry=reference(receiver);
                if (typeof entry.value[Symbol.dispose] === 'function') await entry.value[Symbol.dispose]();
                for (const [key,id] of names) if (id===receiver) names.delete(key);
                ids.delete(entry.value);
                refs.delete(receiver);
                return true;
            }
            if (typeof name!=='string' || !/^[a-zA-Z][a-zA-Z0-9_-]{0,63}$/.test(name)) throw new TypeError('Invalid handle label');
            if (op === 'has') return names.has(name);
            if (op === 'get') {
                if (!names.has(name)) throw new Error('Missing handle label '+name);
                return reference(names.get(name)).value;
            }
            reference(receiver);
            if (names.has(name)) throw new Error('Duplicate handle label '+name);
            if (names.size>=64) throw new RangeError('Maximum 64 handle labels');
            names.set(name,receiver);
            return true;
        }
        let owner=api,fn;
        if (receiver) {
            const entry=reference(receiver);
            owner=entry.value;
            if (op==='read' || op==='write') {
                const field=entry.members.properties.get(name);
                if (!field || !field[op]) throw new TypeError('Cannot '+op+' object property '+name);
                if (op==='read') return returned(owner[name],concurrent);
                owner[name]=args[0];
                return true;
            }
            if (!entry.members.methods.has(name)) throw new TypeError('Unknown object method '+name);
            fn=owner[name];
        } else if (name==='') fn=api;
        else {
            if (!Object.hasOwn(api,name)) throw new TypeError('Unknown addon method '+name);
            fn=api[name];
        }
        if (typeof fn!=='function') throw new TypeError('Not a function: '+name);
        switch(op) {
            case 'construct':
                if (!stateful || receiver) throw new Error('Constructors require session: true');
                if (refs.size>=64) throw new RangeError('Maximum 64 live object handles');
                return Reflect.construct(fn,args);
            case 'callback': {
                const task=callback(fn,owner,args);
                return concurrent ? begin(task) : task;
            }
            case 'call': return returned(Reflect.apply(fn,owner,args),concurrent);
            default: throw new TypeError('Unknown object operation '+op);
        }
    }

    function serve(pipe,api,{addPage,stop,synchronous=[]}) {
        const socket=net.createConnection(pipe);
        notices=net.createConnection(pipe+'-done');
        const lines=require('node:readline').createInterface({input:socket,crlfDelay:Infinity});
        socket.once('close',stop);
        socket.once('connect',()=>socket.write('ready\n'));
        (async()=>{
            for await (const line of lines) {
                try {
                    const msg=JSON.parse(line,fromWire);
                    const value=msg.op==='page' ? addPage(msg) :
                        msg.op==='describe' ? describe(api) : await invoke(api,msg,true,!synchronous.includes(msg.name));
                    socket.write('+'+encode(value,true)+'\n');
                } catch(error) {
                    socket.write('-'+diagnostic(error)+'\n');
                }
            }
        })().catch(error=>socket.destroy(error));
    }

    return {diagnostic,fromWire,describe,encode,callback,invoke,serve};
})();
