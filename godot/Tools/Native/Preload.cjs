'use strict';

// Only the game's fixed preload runs here. There is no general IPC method.
const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('gameAPI',{
    getLaunchMode:()=>ipcRenderer.invoke('drl-mode'),
    loadConfig:file=>ipcRenderer.invoke('drl-table',file),
    loadAllConfigs:()=>ipcRenderer.invoke('drl-tables'),
    listMods:()=>ipcRenderer.invoke('drl-mods'),
    getModConfig:(name,file)=>ipcRenderer.invoke('drl-config',name,file),
    getModLua:(name,file)=>ipcRenderer.invoke('drl-lua',name,file),
    getModAssetPath:(name,file)=>ipcRenderer.invoke('drl-image',name,file),
    setWindowSize:size=>ipcRenderer.invoke('drl-size',size)
});
