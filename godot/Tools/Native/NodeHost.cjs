'use strict';

// Embedded in the game and launched by the game, never read from Mods.
// Only the exact file already locked and approved by the parent can be loaded.
const fs = require('node:fs');
const Module = require('node:module');
const [file, operation, member, events] = process.argv.slice(1);
if (!process.versions.electron || process.platform !== 'win32' || process.arch !== 'x64')
    throw new Error('A Windows x64 Electron runtime with runAsNode enabled is required.');

// A tagged byte string is only valid in a library call. No Node globals
// or Buffer constructors are exposed in the Jint game script.
function reviveBytes(_, value) {
    if (!value || typeof value !== 'object' || !Object.hasOwn(value, '$drlBytes')) return value;
    const bytes = value.$drlBytes;
    if (Object.keys(value).length !== 1 || !Array.isArray(bytes) ||
        !bytes.every(n => Number.isInteger(n) && n >= 0 && n <= 255))
        throw new TypeError('Invalid addon byte array');
    return Buffer.from(bytes);
}

function hook(api,input) {
    if (member === 'load') {
        const entries = [];
        for (const name of JSON.parse(events)) {
            if (!Object.hasOwn(api, name)) continue;
            if (typeof api[name] !== 'function') throw new TypeError(name + ' must be a function');
            entries.push(['hook', name]);
        }
        if (!entries.length) throw new TypeError('No exported game hooks. For a library use nodeModules with jsScripts.');
        if (Object.hasOwn(api, 'load')) {
            const setup = api.load();
            if (!Array.isArray(setup) || setup.some(row => !Array.isArray(row) || !['define','var'].includes(row[0])))
                throw new TypeError('load() must return an array of var or define commands');
            entries.push(...setup);
        }
        return entries;
    }
    if (!Object.hasOwn(api, member)) throw new TypeError('Missing game hook ' + member);
    return api[member](input);
}

// A library need not know about the game. Node-API methods are often
// non-enumerable, so Object.keys() would miss valid exports.
function describe(api) {
    const callable = typeof api === 'function';
    const methods = [];
    const values = Object.create(null);
    for (const key of Object.getOwnPropertyNames(api)) {
        if (callable && ['length','name','prototype','caller','arguments'].includes(key)) continue;
        const descriptor = Object.getOwnPropertyDescriptor(api, key);
        if (typeof descriptor.value === 'function') methods.push(key);
        else if (descriptor.enumerable && Object.hasOwn(descriptor, 'value')) values[key] = descriptor.value;
    }
    if (!callable && !methods.length && !Object.keys(values).length)
        throw new TypeError('No exported methods or JSON constants');
    return {callable, methods, values};
}

function dispatch(api,input) {
    switch (operation) {
        case 'hook': return hook(api,input);
        case 'describe': return describe(api);
        case 'call':
            if (member === '') return api(...input);
            if (!Object.hasOwn(api, member) || typeof api[member] !== 'function')
                throw new TypeError('Unknown addon method ' + member);
            return api[member](...input);
        default: throw new Error('Unknown addon operation ' + operation);
    }
}

try {
    const input = JSON.parse(fs.readFileSync(0, 'utf8'), operation === 'call' ? reviveBytes : undefined);
    const addon = new Module(file);
    addon.filename = file;
    process.dlopen(addon, file);
    const api = addon.exports;
    const result = dispatch(api,input);
    const reply = JSON.stringify(result, function (key, value) {
        if (operation !== 'hook' && this[key] instanceof Uint8Array) return {$drlBytes: Array.from(this[key])};
        if (value && typeof value === 'object' && Object.hasOwn(value, '$drlBytes'))
            throw new TypeError('Reserved addon byte tag');
        if (typeof value === 'undefined' || typeof value === 'function' || typeof value === 'symbol' ||
            typeof value === 'number' && !Number.isFinite(value) || value && typeof value.then === 'function')
            throw new TypeError('Expected synchronous JSON data from the addon');
        return value;
    });
    if (Buffer.byteLength(reply) > 65536) throw new RangeError('Addon response exceeds 64 KiB');
    fs.writeFileSync(1, reply);
} catch (error) {
    // Keep the ABI error visible. The game adds the package path and event.
    if (!(error instanceof Error)) throw error;
    const {electron, modules, napi} = process.versions;
    const reason = error.message.replace(/[\r\n]+/g, ' ').slice(0, 2048);
    fs.writeFileSync(2, `Electron ${electron} (ABI ${modules}, Node-API ${napi}) ${error.name} — ${reason}`);
    process.exitCode = 1;
}
