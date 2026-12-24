// eslint.config.js — 静态检查基线（ESLint v10 flat config）
// 目标：只抓"运行时才会炸"的错误（未定义引用、重复声明、死代码、重复对象键），
// 不做风格管教（var/分号/引号全部放行）。风格统一没有收益，错误消灭才有收益。

// 浏览器宿主全局
const browserGlobals = {
  window: 'readonly', document: 'readonly', navigator: 'readonly',
  localStorage: 'readonly', sessionStorage: 'readonly', indexedDB: 'readonly',
  console: 'readonly', location: 'readonly', alert: 'readonly', confirm: 'readonly',
  setTimeout: 'readonly', clearTimeout: 'readonly',
  setInterval: 'readonly', clearInterval: 'readonly',
  requestAnimationFrame: 'readonly', cancelAnimationFrame: 'readonly',
  AudioContext: 'readonly', webkitAudioContext: 'readonly',
  Audio: 'readonly', Image: 'readonly', Event: 'readonly', CustomEvent: 'readonly',
  HTMLElement: 'readonly', Node: 'readonly', fetch: 'readonly',
  performance: 'readonly',
  // lua-in-js 可选全局：未安装时不存在，lua_runtime.js 有 typeof 守卫
  lua: 'readonly',
  JSON: 'readonly', Math: 'readonly', Date: 'readonly', Object: 'readonly',
  Array: 'readonly', String: 'readonly', Number: 'readonly', Boolean: 'readonly',
  Promise: 'readonly', RegExp: 'readonly', Error: 'readonly', Map: 'readonly',
  Set: 'readonly', Symbol: 'readonly', parseInt: 'readonly', parseFloat: 'readonly',
  isNaN: 'readonly', isFinite: 'readonly', encodeURIComponent: 'readonly',
  decodeURIComponent: 'readonly', Infinity: 'readonly', NaN: 'readonly'
};

// 跨脚本顶层 const 单例（<script> 全局装配，见 ARCHITECTURE.md）
const uiSingletons = {
  TownUI: 'readonly', ZoneUI: 'readonly', ShopUI: 'readonly', BattleUI: 'readonly',
  DialogUI: 'readonly', StoryUI: 'readonly', SaveUI: 'readonly', GoddessUI: 'readonly',
  TitleUI: 'readonly', Components: 'readonly',
  // 阶段 2.5：模块注册表（module_registry.js 首个 script 创建）
  DRL: 'readonly'
};

const nodeGlobals = {
  process: 'readonly', require: 'readonly', module: 'writable',
  exports: 'writable', __dirname: 'readonly', __filename: 'readonly',
  Buffer: 'readonly', global: 'readonly', console: 'readonly',
  setTimeout: 'readonly', clearTimeout: 'readonly',
  setInterval: 'readonly', clearInterval: 'readonly'
};

// 真错误类规则（公共）
const correctnessRules = {
  'no-undef': 'error',
  // builtinGlobals:false —— UI 单例在定义文件里就是 const 声明本身，
  // 不算重复定义（globals 列表只该约束"使用方"）。同作用域真重复仍然报。
  'no-redeclare': ['error', { builtinGlobals: false }],
  'no-dupe-keys': 'error',
  'no-dupe-class-members': 'error',
  'no-dupe-args': 'error',
  'no-dupe-else-if': 'error',
  'no-unreachable': 'error',
  'use-isnan': 'error',
  'valid-typeof': 'error',
  'no-unsafe-negation': 'error',
  'no-unsafe-optional-chaining': 'error',
  'no-promise-executor-return': 'error',
  'require-atomic-updates': 'off', // 对单线程 JS 过度严格
  'no-empty': 'off',               // 空 catch 在本项目有正当用途（降级路径）
  'no-unused-vars': 'off',         // 交给 typecheck/人工；历史代码大量未用参数
  'no-console': 'off',
  'no-var': 'off',
  'no-fallthrough': 'warn',
  'no-constant-condition': ['warn', { checkLoops: false }]
};

module.exports = [
  {
    ignores: [
      'node_modules/**',
      'dist/**',
      'build/**',
      'Mod/**',
      'Mods/**',
      'DragonRidgeLegend_Data/**',
      '.backup_2026-08-08/**',
      '.workbuddy/**',
      'UserData/**'
    ]
  },
  {
    // 渲染层：浏览器环境 + window 单例 + UMD/同构兼容全局
    files: ['src/**/*.js'],
    languageOptions: {
      ecmaVersion: 2022,
      sourceType: 'script',
      globals: { ...browserGlobals, ...uiSingletons, globalThis: 'readonly', require: 'readonly', module: 'readonly' }
    },
    rules: correctnessRules
  },
  {
    // 主进程 / 启动器 / 构建配置：Node 环境
    files: ['main.js', 'preload.js', 'ipc_utils.js', 'launch.js', 'vite.config.js', 'vitest.config.js'],
    languageOptions: {
      ecmaVersion: 2022,
      sourceType: 'commonjs',
      globals: nodeGlobals
    },
    rules: correctnessRules
  },
  {
    // 测试/调试/工具脚本：Node 环境 + 模拟浏览器全局（桩环境 global.window = global）
    files: ['tests/**/*.js', 'tools/**/*.js', '_*.js', 'test_*.js', 'verify_*.js'],
    languageOptions: {
      ecmaVersion: 2022,
      sourceType: 'commonjs',
      globals: { ...nodeGlobals, ...browserGlobals }
    },
    rules: {
      ...correctnessRules,
      // 测试脚本大量使用 `new Promise(r => setTimeout(r, N))` 惯用法，
      // 简洁箭头体返回 timer ID，值永远不会被读取，无实际风险。
      'no-promise-executor-return': 'off'
    }
  }
];
