// index.ts — 引擎层 ES Module 统一入口（Step 1：Vite + TypeScript 模块化架构）
//
// 作用：
// 1. 按严格的依赖拓扑顺序组织 32 个引擎子模块，供 Vite 构建、Vitest/Node 测试、
//    以及后续迁移到 TS 的模块以标准 `import { BattleSys, Config, ... } from './engine'` 方式按需引入。
// 2. 同时保持 `window.DRL` 注册表与 `window.<Name>` 兼容层双向同步。

import './module_registry.js';
import './event_bus.js';
import './config_loader.js';
import './config_schemas.js';
import './config_validator.js';
import './save_manager.js';
import './mod_manager.js';
import './lua_runtime.js';
import './status_effects.js';
import './ending_system.js';
import './random_events.js';
import './level_system.js';
import './skill_system.js';
import './achievement_system.js';
import './shop_system.js';
import './party_system.js';
import './time_system.js';
import './mood_system.js';
import './activity_system.js';
import './npc_relation_system.js';
import './story_engine.js';
import './dialogue_engine.js';
import './audio_system.js';
import './audio_bgm.js';
import './audio_sfx_bank.js';
import './audio_ambience.js';
import './sprite_system.js';
import './scene_backgrounds.js';
import './vfx_system.js';
import { PixiStage, PixiBattleStage, parseHexColor } from './pixi_stage.ts';
import './battle_system.js';
import './battle_boss_ai.js';
import './core.js';

export interface DRLRegistry {
  has(name: string): boolean;
  names(): string[];
  register<T>(name: string, obj: T): T;
  [key: string]: any;
}

const g: any = typeof window !== 'undefined' ? window : globalThis;

export const DRL: DRLRegistry = g.DRL;
export const Events = g.DRL?.Events;
export const Config = g.DRL?.Config;
export const ConfigSchemas = g.DRL?.ConfigSchemas || g.ConfigSchemas;
export const Validator = g.DRL?.Validator;
export const SaveMgr = g.DRL?.SaveMgr;
export const ModMgr = g.DRL?.ModMgr;
export const LuaRT = g.DRL?.LuaRT;
export const StatusFX = g.DRL?.StatusFX;
export const EndingSys = g.DRL?.EndingSys;
export const RandomEvents = g.DRL?.RandomEvents;
export const LevelSys = g.DRL?.LevelSys;
export const SkillSys = g.DRL?.SkillSys;
export const AchieveSys = g.DRL?.AchieveSys;
export const ShopSys = g.DRL?.ShopSys;
export const PartySys = g.DRL?.PartySys;
export const TimeSys = g.DRL?.TimeSys;
export const MoodSys = g.DRL?.MoodSys;
export const ActivitySys = g.DRL?.ActivitySys;
export const NPCRelSys = g.DRL?.NPCRelSys;
export const StoryEng = g.DRL?.StoryEng;
export const DialogueEng = g.DRL?.DialogueEng;
export const AudioSys = g.DRL?.AudioSys;
export const SpriteSys = g.DRL?.SpriteSys;
export const SceneBg = g.DRL?.SceneBg;
export const VfxSys = g.DRL?.VfxSys;
export { PixiStage };
export const BattleSys = g.DRL?.BattleSys;
export const Game = g.DRL?.Game;

// 导出全部引擎类构造器（供单元测试与子类化/多实例测试直接使用）
export const EventBus = g.DRL?.EventBus;
export const ConfigLoader = g.DRL?.ConfigLoader;
export const ConfigValidator = g.DRL?.ConfigValidator;
export const SaveManager = g.DRL?.SaveManager;
export const ModManager = g.DRL?.ModManager;
export const LuaRuntime = g.DRL?.LuaRuntime;
export const StatusEffects = g.DRL?.StatusEffects;
export const EndingSystem = g.DRL?.EndingSystem;
export const LevelSystem = g.DRL?.LevelSystem;
export const SkillSystem = g.DRL?.SkillSystem;
export const AchievementSystem = g.DRL?.AchievementSystem;
export const ShopSystem = g.DRL?.ShopSystem;
export const PartySystem = g.DRL?.PartySystem;
export const TimeSystem = g.DRL?.TimeSystem;
export const MoodSystem = g.DRL?.MoodSystem;
export const ActivitySystem = g.DRL?.ActivitySystem;
export const NPCRelationSystem = g.DRL?.NPCRelationSystem;
export const StoryEngine = g.DRL?.StoryEngine;
export const DialogueEngine = g.DRL?.DialogueEngine;
export const AudioSystem = g.DRL?.AudioSystem;
export const SpriteSystem = g.DRL?.SpriteSystem;
export const SceneBackgrounds = g.DRL?.SceneBackgrounds;
export const VfxSystem = g.DRL?.VfxSystem;
export { PixiBattleStage, parseHexColor };
export const BattleSystem = g.DRL?.BattleSystem;
export const GameCore = g.DRL?.GameCore;

