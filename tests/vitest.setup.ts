// tests/vitest.setup.ts — 为纯 Node 环境下的 Vitest 提供轻量浏览器宿主桩

const g = globalThis as Record<string, unknown>;

if (typeof g.window === 'undefined') {
  g.window = g;
}

if (typeof g.localStorage === 'undefined') {
  const store = new Map<string, string>();
  g.localStorage = {
    getItem: (k: string) => (store.has(k) ? store.get(k)! : null),
    setItem: (k: string, v: string) => { store.set(k, String(v)); },
    removeItem: (k: string) => { store.delete(k); },
    clear: () => { store.clear(); }
  };
}

if (typeof g.document === 'undefined') {
  g.document = {
    getElementById: () => null,
    querySelector: () => null,
    querySelectorAll: () => [],
    createElement: (tag: string) => ({
      tagName: tag.toUpperCase(),
      style: {},
      classList: { add: () => {}, remove: () => {}, toggle: () => {} },
      appendChild: () => {},
      remove: () => {},
      setAttribute: () => {},
      addEventListener: () => {}
    }),
    body: {
      appendChild: () => {},
      classList: { add: () => {}, remove: () => {} }
    },
    head: {
      appendChild: () => {}
    }
  };
}
