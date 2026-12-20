'use strict';

const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('installer', {
  version: () => ipcRenderer.invoke('get-app-version'),
  detect: () => ipcRenderer.invoke('detect-cuphead'),
  browse: () => ipcRenderer.invoke('browse-folder'),
  verify: dir => ipcRenderer.invoke('verify-install', dir),
  open: dir => ipcRenderer.invoke('open-folder', dir),
  steam: () => ipcRenderer.invoke('launch-steam'),
  launch: dir => ipcRenderer.invoke('launch-cuphead', dir),
  install: dir => ipcRenderer.invoke('install', dir),
  onProgress: callback => {
    ipcRenderer.on('install-progress', (_, percent, message) => callback(percent, message));
  },
});
