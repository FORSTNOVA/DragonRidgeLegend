// preact_panel.ts — Preact 声明式 UI 面板运行时与组件（Step 3：Preact UI 面板桥接）
//
// 设计原则：
// 1. 接入 Preact 虚拟 DOM (h, render, Fragment, useState, useEffect)，为 UI 面板提供响应式声明式渲染。
// 2. 通过 `Renderer.mountComponent(title, vnode)` 与既有 `Renderer.setPanel(title, html)` 无缝互操作：
//    当面板调用 `setPanel(title, html)` 时自动卸载旧 Preact 组件，防止 DOM 残留或内存泄漏；
//    当面板调用 `mountComponent(title, vnode)` 时由 Preact 接管 `#action-content`。
// 3. 率先将 SaveUI（存档管理面板）与 GoddessUI（女神像祈福面板）提供 Preact 声明式组件版，
//    并挂载到 `window.DRL.PreactUI`，同时兼容 Vite 构建与 Node/Vitest 单元测试。

import { h, render, VNode } from 'preact';

export interface SaveSlotItem {
  slot: number;
  level?: number;
  playTime?: string | number;
}

export interface SavePanelProps {
  hero: {
    name: string;
    level: number;
    gold: number;
    hp: number;
    maxHp: number;
    potions: number;
  };
  heroTitle: string;
  saves: SaveSlotItem[];
  onLoadSlot: (slot: number) => void;
  onSaveSlot: (slot: number) => void;
  onDeleteSlot: (slot: number) => void;
  onBack: () => void;
}

export function SavePanel(props: SavePanelProps): VNode {
  const { hero, heroTitle, saves, onLoadSlot, onSaveSlot, onDeleteSlot, onBack } = props;
  const findSlot = (s: number) => saves.find((item) => item.slot === s) || null;

  const renderSlotCard = (slot: number, label: string, data: SaveSlotItem | null, canSave: boolean) => {
    const isOccupied = !!data;
    const bgColor = isOccupied ? '#1a1a28' : '#12121a';
    const borderColor = isOccupied ? '#3a3528' : '#1a1a20';
    const titleText = isOccupied
      ? (data?.level ? `Lv.${data.level} · ${data.playTime || '?'}` : '存档数据')
      : '— 空 —';

    return h(
      'div',
      {
        key: slot,
        className: 'flex-between mb-6 p-10',
        style: `background:${bgColor};border:1px solid ${borderColor};border-radius:8px;transition:all 0.2s;`
      },
      [
        h('div', null, [
          h('b', null, label),
          h('br', null),
          h(
            'small',
            null,
            isOccupied
              ? h('span', { className: 'text-warm' }, titleText)
              : h('span', { className: 'text-italic', style: 'color:#4a4a5a;' }, titleText)
          )
        ]),
        h('div', { className: 'flex gap-4' }, [
          isOccupied
            ? h(
                'button',
                {
                  className: 'text-xs p-8',
                  onClick: () => onLoadSlot(slot)
                },
                '📂 读取'
              )
            : null,
          isOccupied
            ? h(
                'button',
                {
                  className: 'text-xs p-8',
                  style: 'background:#3a1a1a;border-color:#6a2a2a;color:#f06060;',
                  onClick: () => onDeleteSlot(slot)
                },
                '🗑'
              )
            : null,
          canSave
            ? h(
                'button',
                {
                  className: 'text-xs p-8',
                  style: 'background:#1a2a1a;border-color:#2a5a2a;color:#60c060;',
                  onClick: () => onSaveSlot(slot)
                },
                '💾 保存'
              )
            : null
        ])
      ]
    );
  };

  return h('div', { className: 'preact-save-panel' }, [
    h('p', { className: 'text-center mb-8 text-sm text-warm-dim' }, '选择一个存档槽进行存档或读取'),
    h(
      'div',
      {
        className: 'flex gap-8 p-8',
        style: 'background:#14141e;border:1px solid #f0c060;border-radius:8px;margin-bottom:10px;align-items:center;'
      },
      [
        h('span', { className: 'text-lg' }, '⚔'),
        h('div', { className: 'flex-1 text-sm' }, [
          h('b', { className: 'text-gold' }, hero.name),
          ` Lv.${hero.level} · ${heroTitle}`,
          h('br', null),
          h(
            'span',
            { className: 'text-warm-dim text-xs' },
            `💰 ${hero.gold}g · ❤ ${hero.hp}/${hero.maxHp} · 药水 ×${hero.potions}`
          )
        ])
      ]
    ),
    renderSlotCard(0, '💾 自动存档', findSlot(0), false),
    ...[1, 2, 3, 4].map((slot) => renderSlotCard(slot, `📁 存档槽 ${slot}`, findSlot(slot), true)),
    h(
      'div',
      { className: 'text-center mt-10' },
      h('button', { onClick: onBack }, '↩ 返回')
    )
  ]);
}

export interface GoddessPanelProps {
  blessingStacks: number;
  canAfford: boolean;
  cost?: number;
  onBless: () => void;
  onBack: () => void;
}

export function GoddessPanel(props: GoddessPanelProps): VNode {
  const { blessingStacks, canAfford, cost = 10, onBless, onBack } = props;

  return h(
    'div',
    { className: 'preact-goddess-panel', style: 'text-align:center;padding:10px 0;position:relative;' },
    [
      h('canvas', {
        id: 'goddess-canvas',
        width: 200,
        height: 120,
        style: 'width:100%;max-width:200px;height:120px;display:block;margin:0 auto 8px;border-radius:8px;'
      }),
      blessingStacks > 0
        ? h('p', { style: 'color:#c0b090;font-size:13px;line-height:1.8;margin-bottom:12px;' }, [
            '女神艾瑟琳的恩赐笼罩着你。',
            h('br', null),
            '当前祈福：',
            h(
              'span',
              { style: 'color:#f0c060;font-size:18px;font-weight:bold;' },
              `剩余 ${blessingStacks} 场战斗`
            ),
            '（每场攻击力 +10%）'
          ])
        : h(
            'p',
            { style: 'color:#c0b090;font-size:13px;line-height:1.8;margin-bottom:12px;' },
            '女神艾瑟琳静静伫立，她的目光温柔而深邃。传说她在远古时代守护着这片土地，用神圣之力庇佑每一位勇敢的冒险者。'
          ),
      h(
        'div',
        {
          style: 'background:#1a1a28;border:1px solid #3a3028;border-radius:6px;padding:12px;margin-bottom:12px;'
        },
        [
          h('p', { style: 'color:#f0c060;font-size:14px;margin-bottom:6px;' }, '✨ 祈福（战斗祝福）'),
          h('p', { style: 'color:#8a7a5a;font-size:12px;margin-bottom:8px;' }, [
            '消耗 ',
            h('span', { className: 'gold' }, `${cost} 金币`),
            '，获得1场战斗的祝福',
            h('br', null),
            '有祝福时：',
            h('span', { style: 'color:#f0a040;' }, '整场战斗攻击力 +10%'),
            '（可叠加场次）'
          ]),
          h(
            'button',
            {
              className: 'primary',
              disabled: !canAfford,
              onClick: onBless
            },
            `🙏 祈福（${cost}g）${blessingStacks > 0 ? ' — 剩余' + blessingStacks + '场' : ''}`
          ),
          !canAfford
            ? h('p', { style: 'color:#f06060;font-size:12px;margin-top:6px;' }, '💰 金币不足，无法祈福')
            : null
        ]
      ),
      h('p', { style: 'color:#8a7a5a;font-size:11px;margin-bottom:4px;' }, '💀 战败后，女神像会在此处将你复活'),
      h('p', { style: 'color:#f06060;font-size:11px;' }, '⚠ 复活将失去所有金币与装备'),
      h('div', { style: 'margin-top:12px;' }, h('button', { onClick: onBack }, '↩ 返回村庄'))
    ]
  );
}

// ── 面板挂载管理器（与 Renderer.setPanel 双向桥接） ──────────────
let mountedContainer: HTMLElement | null = null;

export function mountPreactPanel(title: string, vnode: VNode, containerId = 'action-content'): boolean {
  if (typeof document === 'undefined') return false;
  const titleEl = document.getElementById('panel-title');
  if (titleEl) titleEl.textContent = title;
  const container = document.getElementById(containerId);
  if (!container) return false;
  mountedContainer = container;
  render(vnode, container);
  return true;
}

export function unmountPreactPanel(): void {
  if (mountedContainer) {
    try {
      render(null, mountedContainer);
    } catch (e) {}
    mountedContainer = null;
  }
}

export const PreactUI = {
  h,
  render,
  SavePanel,
  GoddessPanel,
  mountPreactPanel,
  unmountPreactPanel
};

const g: any = typeof window !== 'undefined' ? window : globalThis;
if (g && g.DRL && typeof g.DRL.register === 'function') {
  g.DRL.register('PreactUI', PreactUI);
} else if (g) {
  g.PreactUI = PreactUI;
}
