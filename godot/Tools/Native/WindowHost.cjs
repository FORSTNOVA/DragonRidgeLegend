// This is the trusted main process. Page code runs only inside Chromium.
// The embedded preload exposes only package-scoped data and window sizing.
const {app,BrowserWindow,session,ipcMain,screen}=require('electron');
const data=require('./resources.json');
const fs=require('node:fs');
const path=require('node:path');
const preload=path.join(__dirname,'preload.cjs');

function handle(channel,fn) {
    ipcMain.handle(channel,(event,...args)=>{
        const win=BrowserWindow.fromWebContents(event.sender);
        if (!win || event.senderFrame!==event.sender.mainFrame || !event.senderFrame.url.startsWith('data:text/html;base64,'))
            throw new Error('Only an approved top-level page may use gameAPI.');
        return fn(win,...args);
    });
}

function resource(assets,name,file) {
    if (name!==data.package.name || typeof file!=='string') throw new Error('Unknown page package or resource');
    const key=file.replaceAll('\\','/');
    if (!Object.hasOwn(assets,key)) throw new Error('Resource outside this package manifest: '+key);
    return assets[key];
}

const sizes={small:[520,720],medium:[640,800],large:[820,900],full:[960,1040]};
handle('drl-mode',()=>data.launch);
handle('drl-table',(_win,file)=>{
    if (typeof file!=='string') throw new TypeError('Expected a table path');
    const key='/'+file.replaceAll('\\','/');
    if (!Object.hasOwn(data.catalog,key)) throw new Error('Unknown game table '+key);
    return data.catalog[key];
});
handle('drl-tables',()=>data.catalog);
handle('drl-mods',()=>[data.package]);
handle('drl-config',(_win,name,file)=>resource(data.config,name,file));
handle('drl-lua',(_win,name,file)=>resource(data.lua,name,file));
handle('drl-image',(_win,name,file)=>{
    const asset=resource(data.images,name,file);
    return 'data:image/png;base64,'+fs.readFileSync(path.join(__dirname,asset),'base64');
});
handle('drl-size',(win,size)=>{
    if (typeof size!=='string' || !Object.hasOwn(sizes,size)) throw new Error('Unknown window size');
    win.setSize(...sizes[size],true);
    win.center();
    return true;
});
const pages=new Map();
const channel=process.env.DRL_WINDOW_CHANNEL;
if (!channel || !channel.startsWith('\\\\.\\pipe\\drl-')) throw new Error('Missing game window channel.');
delete process.env.DRL_WINDOW_CHANNEL;
app.disableHardwareAcceleration();
app.setPath('sessionData',app.getPath('userData'));
app.on('window-all-closed',()=>{ /* The game owns the session until it disconnects. */ });

function addPage({name,html}) {
    if (pages.has(name)) throw new Error('Page already registered '+name);
    const policy="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:; base-uri 'none'; form-action 'none'; frame-src 'none'; object-src 'none'";
    const head='<!doctype html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="'+policy+'">';
    const source=Buffer.from(html,'base64').toString('utf8').replace(/^\s*<!doctype\s+html\s*>/i,'');
    pages.set(name,'data:text/html;base64,'+Buffer.from(head+source).toString('base64'));
    return true;
}

// Executed in an isolated Chromium world. Keep only the current script
// event's node references. Page code cannot read or replace this table.
function operate(first,op,index,key,...args) {
    if (first) globalThis.nodes=[document];
    const nodes=globalThis.nodes;
    if (!nodes || !nodes[index]) throw new Error('Document was replaced');
    const target=nodes[index];
    function remember(node) {
        if (node===null) return null;
        const existing=nodes.indexOf(node);
        if (existing>=0) return existing;
        if (nodes.length>256) throw new RangeError('Maximum 256 DOM nodes per event');
        return nodes.push(node)-1;
    }
    switch (op) {
        case 'select': return remember(target[key](...args));
        case 'all': return Array.from(target[key](...args),remember);
        case 'read': return target[key];
        case 'write': target[key]=args[0]; return;
        case 'node': return remember(target[key]);
        case 'call': return target[key](...args);
        case 'child': target[key](nodes[args[0]]); return;
        case 'rect': return target.getBoundingClientRect().toJSON();
        case 'class': return target.classList[key](...args);
        default: throw new TypeError('Unknown DOM operation');
    }
}

const panels=new Map();
const desktop={
    getAllWindows:()=>[...panels.values()],
    getFocusedWindow() {
        const win=BrowserWindow.getFocusedWindow();
        return win ? panels.get(win.id) : null;
    },
    fromId(id) {
        if (!Number.isInteger(id)) throw new TypeError('Expected a window id');
        return panels.has(id) ? panels.get(id) : null;
    }
};

function dimensions(width,height) {
    if (![width,height].every(n=>Number.isInteger(n) && n>=160 && n<=1920))
        throw new RangeError('Invalid window size');
}

class Panel {
    #window;
    #id;
    #loaded=false;
    #visible;
    #error;
    constructor(options={}) {
        if (!options || typeof options!=='object' || Array.isArray(options))
            throw new TypeError('Expected BrowserWindow options');
        for (const [key,value] of Object.entries(options)) {
            switch(key) {
                case 'width': case 'height': case 'minWidth': case 'minHeight':
                    if (!Number.isInteger(value) || value<160 || value>1920) throw new RangeError('Invalid window '+key);
                    break;
                case 'title':
                    if (typeof value!=='string' || value.length>128) throw new TypeError('Invalid window title');
                    break;
                case 'resizable': case 'show': case 'useContentSize':
                    if (typeof value!=='boolean') throw new TypeError('Expected boolean '+key);
                    break;
                default: throw new TypeError('Unsupported BrowserWindow option '+key);
            }
        }
        if (BrowserWindow.getAllWindows().length>=4) throw new RangeError('Maximum four open windows');
        this.#visible=options.show!==false;
        const win=this.#window=new BrowserWindow({
            width:480,height:560,useContentSize:true,...options,show:false,
            backgroundColor:'#0d1927',
            webPreferences:{
                partition:'drl-local-pages',preload,sandbox:true,contextIsolation:true,nodeIntegration:false,
                nodeIntegrationInWorker:false,webviewTag:false,webSecurity:true,devTools:false,
                disableDialogs:true,allowRunningInsecureContent:false,backgroundThrottling:false
            }
        });
        this.#id=win.id;
        panels.set(this.#id,this);
        win.once('closed',()=>panels.delete(this.#id));
        win.removeMenu();
        const contents=win.webContents;
        contents.setWindowOpenHandler(()=>({action:'deny'}));
        for (const event of ['will-navigate','will-frame-navigate','will-attach-webview','will-redirect','will-prevent-unload'])
            contents.on(event,e=>e.preventDefault());
        contents.on('page-title-updated',e=>{if (Object.hasOwn(options,'title')) e.preventDefault();});
        contents.on('render-process-gone',(_,detail)=>{this.#error='Renderer stopped: '+detail.reason;});
        contents.on('console-message',(_,level,message,line)=>{
            if (level===3) this.#error='Page error at line '+line+': '+message.slice(0,512);
        });
    }
    #check() {
        if (this.#error) throw new Error(this.#error);
        if (this.#window.isDestroyed()) throw new Error('Window closed');
    }
    async loadFile(file) {
        this.#check();
        if (!pages.has(file)) throw new Error('Undeclared electronPages file '+file);
        this.#loaded=false;
        await this.#window.loadURL(pages.get(file));
        this.#check();
        this.#loaded=true;
        if (this.#visible) this.#window.showInactive();
        return true;
    }
    #ready() {
        this.#check();
        if (!this.#loaded) throw new Error('Use loadFile before accessing the document.');
    }
    async #evaluate(request) {
        let result;
        try { result=await request; }
        catch (error) {
            // Chromium may reject with only "Script failed to execute".
            // Include the exception reported by this window's console.
            if (this.#error) throw new Error(this.#error+' ('+error.message+')',{cause:error});
            throw error;
        }
        this.#check();
        return result;
    }
    async accessDocument(...args) {
        this.#ready();
        const code='('+operate.toString()+')(...'+JSON.stringify(args)+')';
        return this.#evaluate(this.#window.webContents.executeJavaScriptInIsolatedWorld(1001,[{code}]));
    }
    async executeJavaScript(code) {
        this.#ready();
        if (typeof code!=='string') throw new TypeError('Expected JavaScript source text');
        return this.#evaluate(this.#window.webContents.executeJavaScript(code));
    }
    getTitle() { this.#check(); return this.#window.getTitle(); }
    setTitle(title) {
        this.#check();
        if (typeof title!=='string' || title.length>128) throw new TypeError('Invalid window title');
        this.#window.setTitle(title);
        return true;
    }
    getId() { return this.#id; }
    getSize() { this.#check(); return this.#window.getSize(); }
    setSize(width,height) {
        this.#check();
        dimensions(width,height);
        this.#window.setSize(width,height);
    }
    getPosition() { this.#check(); return this.#window.getPosition(); }
    setPosition(x,y) {
        this.#check();
        if (!Number.isInteger(x) || !Number.isInteger(y) ||
            !screen.getAllDisplays().some(({workArea:r})=>x>=r.x && y>=r.y &&
                x<r.x+r.width && y<r.y+r.height)) throw new RangeError('Invalid window position');
        this.#window.setPosition(x,y);
    }
    getBounds() { this.#check(); return this.#window.getBounds(); }
    isFocused() { this.#check(); return this.#window.isFocused(); }
    center() { this.#check(); this.#window.center(); return true; }
    getContentSize() { this.#check(); return this.#window.getContentSize(); }
    setContentSize(width,height) {
        this.#check();
        dimensions(width,height);
        this.#window.setContentSize(width,height);
        return true;
    }
    isVisible() { this.#check(); return this.#window.isVisible(); }
    isDestroyed() { return this.#window.isDestroyed(); }
    show() { this.#ready(); this.#visible=true; this.#window.showInactive(); return true; }
    focus() { this.#ready(); this.#window.focus(); return true; }
    hide() { this.#check(); this.#visible=false; this.#window.hide(); return true; }
    close() { this.#check(); this.#window.close(); return true; }
    destroy() { this.#check(); this.#window.destroy(); return true; }
    [Symbol.dispose]() { if (!this.#window.isDestroyed()) this.#window.destroy(); }
}

app.whenReady().then(()=>{
    const isolated=session.fromPartition('drl-local-pages',{cache:false});
    isolated.setPermissionCheckHandler(()=>false);
    isolated.setPermissionRequestHandler((_contents,_permission,done)=>done(false));
    isolated.on('will-download',e=>e.preventDefault());
    isolated.webRequest.onBeforeRequest((details,respond)=>respond({cancel:!details.url.startsWith('data:')}));
    // DOM property access must return immediately to Jint. Page navigation
    // and renderer promises can resolve in any order, just like native calls.
    wire.serve(channel,{BrowserWindow:Panel,...desktop},{addPage,synchronous:['accessDocument'],stop:()=>app.exit(0)});
}).catch(error=>{
    process.stderr.write(wire.diagnostic(error)+'\n');
    app.exit(1);
});
