/**
 * tests/modern_stack.test.ts — 现代化技术栈 (Vite + TypeScript + Zod + Preact + PixiJS + Vitest) 集成测试
 */

import { describe, it, expect, beforeEach } from 'vitest';
import {
  DRL,
  Events,
  ConfigSchemas,
  PixiStage,
  PixiBattleStage,
  parseHexColor,
  SaveMgr,
  BattleSys,
  SkillSys,
  Game
} from '../src/engine/index.ts';
import {
  SavePanel,
  GoddessPanel,
  PreactUI,
  type SaveSlotItem
} from '../src/ui/preact_panel.ts';

describe('Step 1: Vite + TypeScript ES Module Engine Entry', () => {
  it('registers all core engine systems on DRL namespace', () => {
    expect(DRL).toBeDefined();
    expect(Events).toBeDefined();
    expect(ConfigSchemas).toBeDefined();
    expect(PixiStage).toBeDefined();
    expect(SaveMgr).toBeDefined();
    expect(BattleSys).toBeDefined();
    expect(SkillSys).toBeDefined();
    expect(Game).toBeDefined();
    expect(DRL.PixiStage).toBe(PixiStage);
  });

  it('supports typed EventBus pub/sub and once()', () => {
    let count = 0;
    let receivedPayload: unknown = null;
    Events.markOptional('vitest:ping');
    Events.once('vitest:ping', (payload: unknown) => {
      count += 1;
      receivedPayload = payload;
    });
    Events.emit('vitest:ping', { ok: true });
    Events.emit('vitest:ping', { ok: false });
    expect(count).toBe(1);
    expect(receivedPayload).toEqual({ ok: true });
  });
});

describe('Step 2: Zod Schema Contract & Cross-Table Validation', () => {
  it('validates legal EnemyTemplateConfig & SkillConfig records and rejects invalid ones via Zod', () => {
    expect(ConfigSchemas.hasZod).toBe(true);

    const validEnemyRes = ConfigSchemas.schemas.EnemyTemplateConfig.safeParse({
      goblin_scout: {
        name: '哥布林斥候',
        hp: 45,
        atk: 9,
        def: 2,
        xp: 15,
        gold: [5, 12],
        special: '偷袭',
        boss: false,
        story: '潜伏在林间的哥布林斥候。'
      }
    });
    expect(validEnemyRes.success).toBe(true);

    const invalidEnemyRes = ConfigSchemas.schemas.EnemyTemplateConfig.safeParse({
      broken_mob: {
        name: '',
        hp: -10,
        atk: 5,
        def: 1,
        gold: [5]
      }
    });
    expect(invalidEnemyRes.success).toBe(false);
  });

  it('catches cross-table foreign key violations in validateAllTables', () => {
    const issues = ConfigSchemas.validateAllTables({
      EnemyTemplateConfig: {
        goblin_scout: { name: '哥布林斥候', hp: 45, atk: 9, def: 2, gold: [5, 10] }
      },
      EnemyPoolConfig: {
        pool_forest: {
          formations: [{ front: ['goblin_scout', 'enemy_missing_fk'], back: [] }]
        }
      },
      ZoneConfig: {
        zone_forest: {
          key: 'zone_forest',
          nameKey: 'zone.forest',
          enemyPoolKey: 'pool_missing_fk'
        }
      }
    });

    expect(Array.isArray(issues)).toBe(true);
    expect(issues.some((i: { msg: string }) => i.msg.includes('enemy_missing_fk'))).toBe(true);
    expect(issues.some((i: { msg: string }) => i.msg.includes('pool_missing_fk'))).toBe(true);
  });
});

describe('Step 3: Preact Declarative UI Panels (SavePanel & GoddessPanel)', () => {
  it('exposes PreactUI on DRL and builds SavePanel VNode tree with slot actions', () => {
    expect(DRL.PreactUI).toBe(PreactUI);

    let savedSlot = -1;
    let loadedSlot = -1;
    let deletedSlot = -1;
    let backed = false;

    const saves: SaveSlotItem[] = [
      { slot: 0, level: 5, playTime: '01:20' },
      { slot: 1, level: 6, playTime: '02:15' }
    ];

    const vnode = SavePanel({
      hero: {
        name: '亚瑟',
        level: 6,
        gold: 320,
        hp: 110,
        maxHp: 120,
        potions: 3
      },
      heroTitle: '见习剑士',
      saves,
      onLoadSlot: (s) => { loadedSlot = s; },
      onSaveSlot: (s) => { savedSlot = s; },
      onDeleteSlot: (s) => { deletedSlot = s; },
      onBack: () => { backed = true; }
    });

    expect(vnode).toBeDefined();
    expect(vnode.type).toBe('div');
    expect((vnode.props as { className?: string }).className).toBe('preact-save-panel');

    const children = vnode.props.children as Array<any>;
    // [0] tip <p>, [1] hero card, [2] slot 0 card, [3..6] slot 1..4 cards, [7] back div
    const slot0Card = children[2];
    const slot1Card = children[3];
    expect(slot0Card.key).toBe(0);
    expect(slot1Card.key).toBe(1);

    // Slot 0 has Load & Delete buttons, but NO manual Save button (canSave = false)
    const slot0Btns = (slot0Card.props.children[1].props.children as Array<any>).filter(Boolean);
    expect(slot0Btns).toHaveLength(2);
    slot0Btns[0].props.onClick();
    expect(loadedSlot).toBe(0);
    slot0Btns[1].props.onClick();
    expect(deletedSlot).toBe(0);

    // Slot 1 has Load, Delete, and Save buttons (canSave = true)
    const slot1Btns = (slot1Card.props.children[1].props.children as Array<any>).filter(Boolean);
    expect(slot1Btns).toHaveLength(3);
    slot1Btns[2].props.onClick();
    expect(savedSlot).toBe(1);

    // Back button
    const backContainer = children[7];
    backContainer.props.children.props.onClick();
    expect(backed).toBe(true);
  });

  it('builds GoddessPanel VNode tree and invokes blessing callback', () => {
    let blessed = false;
    let backed = false;

    const vnode = GoddessPanel({
      blessingStacks: 2,
      canAfford: true,
      cost: 10,
      onBless: () => { blessed = true; },
      onBack: () => { backed = true; }
    });

    expect(vnode).toBeDefined();
    expect((vnode.props as { className?: string }).className).toBe('preact-goddess-panel');

    const children = vnode.props.children as Array<any>;
    const blessBox = children[2];
    const blessBtn = (blessBox.props.children as Array<any>)[2];
    expect(blessBtn.props.disabled).toBe(false);
    blessBtn.props.onClick();
    expect(blessed).toBe(true);

    const backDiv = children[5];
    backDiv.props.children.props.onClick();
    expect(backed).toBe(true);
  });
});

describe('Step 4: PixiJS Battle Stage Particle Simulation', () => {
  let stage: PixiBattleStage;

  beforeEach(() => {
    stage = new PixiBattleStage();
  });

  it('parses CSS hex colors into 24-bit numbers accurately', () => {
    expect(parseHexColor('#ffaa00')).toBe(0xffaa00);
    expect(parseHexColor('#f0a')).toBe(0xff00aa);
    expect(parseHexColor('invalid')).toBe(0xf0c060);
  });

  it('spawns particles on emitBurst and decays/cleans them up via step(dt)', () => {
    const spawned = stage.emitBurst({
      x: 120,
      y: 80,
      colors: ['#ff5500'],
      count: 16,
      shape: 'slash'
    });

    expect(spawned).toHaveLength(16);
    expect(stage.particles).toHaveLength(16);

    const p0Before = { ...stage.particles[0] };
    // Advance simulation by 0.2 seconds
    stage.step(0.2);
    expect(stage.particles).toHaveLength(16);

    const p0After = stage.particles[0];
    expect(p0After.x).not.toBe(p0Before.x);
    expect(p0After.life).toBeGreaterThan(p0Before.life);
    expect(p0After.alpha).toBeLessThan(1);

    // Advance simulation by 2.0 seconds so all particles expire
    stage.step(2.0);
    expect(stage.particles).toHaveLength(0);
  });

  it('caps active particles at maxParticles to prevent frame drops', () => {
    for (let i = 0; i < 10; i++) {
      stage.emitBurst({ x: 100, y: 100, count: 30, shape: 'spark' });
    }
    expect(stage.particles.length).toBeLessThanOrEqual(stage.maxParticles);
    stage.clear();
    expect(stage.particles).toHaveLength(0);
  });
});
