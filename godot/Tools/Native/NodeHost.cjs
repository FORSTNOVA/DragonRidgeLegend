// Embedded in the game. In this entry point Electron runs in Node mode.
const fs = require('node:fs');
const Module = require('node:module');
const [file,operation,member,names,asyncNames] = process.argv.slice(1);
if (!process.versions.electron || process.platform !== 'win32' || process.arch !== 'x64')
    throw new Error('A Windows x64 Electron runtime with runAsNode enabled is required.');

async function hook(api,input) {
    const deferred=JSON.parse(asyncNames);
    async function run(args) {
        if (!Object.hasOwn(api,member)) throw new TypeError('Missing game hook '+member);
        if (!deferred.includes(member)) return api[member](...args);
        const result=await wire.callback(api[member],api,args);
        if (Object.hasOwn(result,'error')) throw new Error(result.error);
        if (result.values.length!==1) throw new TypeError('Expected one callback command list');
        return result.values[0];
    }
    if (member!=='load') return run([input]);
    const entries=[];
    for (const name of deferred)
        if (!Object.hasOwn(api,name)) throw new TypeError('Missing callback export '+name);
    for (const name of JSON.parse(names)) {
        if (!Object.hasOwn(api,name)) continue;
        if (typeof api[name]!=='function') throw new TypeError(name+' must be a function');
        entries.push(['hook',name]);
    }
    if (!entries.length) throw new TypeError('No exported game hooks. For a library use nodeModules with jsScripts.');
    if (Object.hasOwn(api,'load')) {
        const setup=await run([]);
        if (!Array.isArray(setup) || setup.some(row=>!Array.isArray(row) || !['define','var'].includes(row[0])))
            throw new TypeError('load() must return an array of var or define commands');
        entries.push(...setup);
    }
    return entries;
}

async function dispatch() {
    const addon=new Module(file);
    addon.filename=file;
    process.dlopen(addon,file);
    const api=addon.exports;
    if (operation==='session') {
        wire.serve(member,api,{stop:()=>process.exit(0)});
        return;
    }
    const input=JSON.parse(fs.readFileSync(0,'utf8'),operation==='call' ? wire.fromWire : undefined);
    let result;
    switch (operation) {
        case 'hook': result=await hook(api,input); break;
        case 'describe': result=wire.describe(api); break;
        case 'call': result=await wire.invoke(api,input,false); break;
        default: throw new Error('Unknown addon operation '+operation);
    }
    fs.writeFileSync(1,wire.encode(result,false,operation==='hook'));
}

// Keep a pending Promise alive until the parent's deadline even when there
// are no other active Node handles.
const deadline=setTimeout(()=>{throw new Error('Unresolved native operation');},6000);
dispatch().catch(error=>{
    fs.writeFileSync(2,wire.diagnostic(error));
    process.exitCode=1;
}).finally(()=>clearTimeout(deadline));
