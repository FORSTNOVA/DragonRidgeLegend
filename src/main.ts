// main.ts — Vite + TypeScript 应用总入口（Step 1）
//
// 串联 Engine (ES Module) → UI 面板层 → Bootstrap (app.js) → Debug Console。
// 支持 `npm run dev` (Vite HMR) 与 `npm run build:web` (Vite Rollup 产物)。

import './engine/index.ts';

// UI modules
import './ui/components.js';
import './ui/preact_panel.ts';
import './ui/renderer.js';
import './ui/town_ui.js';
import './ui/town_schedule.js';
import './ui/battle_ui.js';
import './ui/battle_render.js';
import './ui/battle_settlement.js';
import './ui/shop_ui.js';
import './ui/zone_ui.js';
import './ui/dialog_ui.js';
import './ui/story_ui.js';
import './ui/save_ui.js';
import './ui/goddess_ui.js';
import './ui/title_ui.js';
import './ui/title_background.js';

// Bootstrap & Debug Console
import './app.js';
import './ui/debug_console.js';

export * from './engine/index.ts';
