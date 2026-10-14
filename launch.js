// launcher.js — Strip ELECTRON_RUN_AS_NODE and spawn Electron
// Workaround for VS Code extension host injecting ELECTRON_RUN_AS_NODE=1
// See: https://github.com/electron/electron/issues/49034

const { spawn } = require('child_process');
const path = require('path');

// Remove the problematic env var
delete process.env.ELECTRON_RUN_AS_NODE;

const electronPath = require('electron');
const args = [path.resolve(__dirname), ...process.argv.slice(2)];

const child = spawn(electronPath, args, {
  stdio: 'inherit',
  env: process.env,
  windowsHide: false
});

child.on('close', (code) => process.exit(code));
