// globals.d.ts — 全局单例类型声明
// 项目无构建步骤，所有模块通过 window 单例互相调用（见 ARCHITECTURE.md）。
// 这里给 Window 加索引签名，消除 checkJs 下 window.Xxx 的"属性不存在"噪音，
// 同时把跨脚本的顶层 const（如 TownUI、TitleUI）声明为全局 any。

interface Window {
  [key: string]: any;
}

declare var TownUI: any;
declare var ZoneUI: any;
declare var ShopUI: any;
declare var BattleUI: any;
declare var DialogUI: any;
declare var StoryUI: any;
declare var SaveUI: any;
declare var GoddessUI: any;
declare var TitleUI: any;
declare var Components: any;