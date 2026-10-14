# 龙脊传说 — 技术美术优化路线图

> 项目：DragonRidgeLegend | 引擎：Electron 28 + HTML/CSS/JS | 类型：RPG
> 技术美术审核日期：2026-08-08

---

## 一、本轮已完成（v1.0 VFX 系统）

| 模块 | 文件 | 功能 |
|------|------|------|
| VFX 核心引擎 | `src/engine/vfx_system.js` | DOM 粒子发射器、7 种预设（slash/spark/fire/heal/dark/lightning/impact）、屏幕特效（闪光/震动/冻结/压暗）、场景转场、BOSS 出场光晕 |
| VFX 样式表 | `src/styles/vfx.css` | 粒子飞行动画、震屏关键帧、冻结帧高亮、画面压暗、转场动画、浮动伤害强化 |
| 战斗集成 | `src/ui/battle_ui.js` | 攻击→粒子+震屏、暴击→冻结帧+闪光、技能→分类 VFX（9 技能各不同）、受击→红光闪屏、防御→格挡火花、治疗→绿光粒子、敌人死亡→火焰+火花、BOSS 击杀→加强版特效 |
| 渲染集成 | `src/ui/renderer.js` | HP<30% → 红色画面边缘压暗 |

### 技术选型说明

- **为什么不做 Canvas/WebGL**：项目是 DOM 渲染的 Electron RPG，引入 Canvas 需要重构整个渲染管线。当前方案在 DOM 层实现等效 VFX，零破坏性。
- **性能设计**：粒子池上限 40 个，超出自动裁剪；所有动画使用 CSS `will-change` 启用 GPU 合成层；粒子生命周期自动回收。

---

## 二、下一步优化（按优先级）

### P0：音效系统（战斗反馈闭环）

当前 audio 目录为空，视觉 VFX 的效果会被"静音战斗"稀释。

**方案**：
- 在 `DragonRidgeLegend_Data/StreamingAssets/assets/audio/sfx/` 添加基础音效
- 音效资源建议：https://freesound.org 或 https://mixkit.co/free-sound-effects/
- 挂载点：在 `vfx_system.js` 每个 `hit*()` 方法中预留 `AudioSys.play('sfx_xxx')` 调用

**最小音效清单**（10 个）：
```
sfx_slash.wav    — 普通攻击
sfx_crit.wav     — 暴击
sfx_skill.wav    — 技能释放
sfx_hit.wav      — 受击
sfx_heal.wav     — 治疗
sfx_block.wav    — 格挡
sfx_death.wav    — 敌人死亡
sfx_boss_death.wav — BOSS 死亡
sfx_levelup.wav  — 升级
sfx_victory.wav  — 战斗胜利
```

### P1：美术资产填充（视觉辨识度）

所有 images 目录为空，敌人用 emoji 表示。需要至少：
- 每个敌人类型 1 张精灵图（~20 种敌人）
- 4 个城镇背景图
- 武器/防具图标
- UI 装饰元素（边框、按钮纹理）

### P2：Canvas 场景背景（氛围升级）

当前场景背景为纯 CSS 渐变色。建议为 4 个城镇+6 个区域添加 Canvas 绘制的像素风静态背景：
- 阿什福德村：田园村庄 + 远山 + 炊烟
- 磐石镇：矿山小镇 + 锻造炉火光
- 辉石城：中世纪城堡 + 辉光石塔
- 王都：皇宫远景 + 街道

### P3：标题画面增强

当前标题画面有 Canvas 元素但未充分利用。可添加：
- 星空粒子背景（Canvas 绘制）
- 标题文字呼吸光效
- 剑的镜面反射动画

---

## 三、性能预算

| 指标 | 当前 | 目标 | 说明 |
|------|------|------|------|
| 粒子同时上限 | 40 | 40 | 已实现 |
| 单帧 CSS 动画数 | 3-5 | ≤ 8 | DOM 动画避开 layout thrashing |
| 最大 DOM 节点 | ~500 | ≤ 800 | VFX 层不应超过总量 30% |
| 内存 | ~80MB | ≤ 150MB | Electron 基线 ~60MB |

---

## 四、维护约定

1. **新增技能 VFX**：在 `vfx_system.js` `hitSkill()` 的 switch 中添加新 case
2. **新增粒子预设**：在 `_presets` getter 中添加新 preset 对象
3. **CSS 动画**：所有新动画放在 `vfx.css`，不修改 `main.css`
4. **性能回归**：任何新增粒子预设需确认 `maxParticles` 不过载
