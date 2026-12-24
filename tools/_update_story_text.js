// tools/_update_story_text.js — 剧情文本新增/改写（中英同步）
//
// 阶段 3.3 · 剧情流畅性修复：
//   新增 2 条过渡旁白（章节衔接）
//   改写 2 条重复文本（消除剧情内重复台词）
// 用法：node tools/_update_story_text.js [--dry]

const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData_Loc');
const ZH = path.join(SA, 'LocalText_zh-CN.json');
const EN = path.join(SA, 'LocalText_en.json');
const DRY = process.argv.includes('--dry');

const ENTRIES = [
  {
    key: 'narrative_departure_village',
    zh: '艾伦没有再说什么，只是轻轻拍了拍你的肩膀。你转身走向村口的时候，身后传来铁匠汉斯的喊声——「别死在外头啊，小子！」那是第一次有人用这种语气喊你的名字，像是玩笑，又像是真的担心。钟楼敲响了一声，替你数着离家的步子。',
    en: "Allen said nothing more, only a light pat on your shoulder. As you turned toward the village gate, the blacksmith Han shouted after you — \"Don't die out there, kid!\" It was the first time someone said your name like that, half joking, half worried. The bell tower struck once, counting your steps away from home."
  },
  {
    key: 'narrative_leave_cavern',
    zh: '你从洞窟深处走出来时，天光已经斜了。风从山脊吹下来，带着火山灰干燥的气息。穿过磐石镇的喧嚣、辉石城的钟声，还有无数双打量你的眼睛之后，龙脊峰就在那里了——暗影魔龙沉睡的地方。',
    en: 'When you walked out from deep inside the cavern, the daylight had already slanted. Wind came down from the ridge carrying the dry scent of volcanic ash. Past the noise of Boulder Town, past the bells of Luminara City, past countless pairs of eyes measuring you — the Dragon Ridge was there, where the Shadow Dragon lay sleeping.'
  },
  {
    // 原内容与 dialogue_elder_cavern_hint_text 完全相同（艾伦升级评语 vs 洞窟提示，语境不同却复制）
    key: 'dialogue_elder_level4',
    zh: '才四级就敢往洞窟深处闯？……不错。但听好了，暗影不会因为你有胆量，就对你手下留情。',
    en: 'Bold enough to push deep into the cavern at level four? ...Good. But hear me — the shadows will not spare you just because you have courage.'
  },
  {
    // 原内容与 dialogue_elder_forest_continue_text 完全相同（村中寒暄兜底 vs 升级剧情评语）
    key: 'dialogue_elder_level2_default',
    zh: '有进步。继续保持，里奥——总有一天你会强到不需要我给你指路。',
    en: 'You are improving. Keep going, Rio — one day you will be strong enough not to need me pointing the way.'
  }
];

const zh = JSON.parse(fs.readFileSync(ZH, 'utf8'));
const en = JSON.parse(fs.readFileSync(EN, 'utf8'));

let added = 0, updated = 0;
for (const e of ENTRIES) {
  const existedZh = zh[e.key] !== undefined;
  const existedEn = en[e.key] !== undefined;
  zh[e.key] = { 'zh-CN': e.zh };
  en[e.key] = { en: e.en };
  if (existedZh && existedEn) updated++;
  else { added++; console.log(`  + 新增 ${e.key}`); }
}
console.log(`[story-text] 新增 ${added} 条，改写 ${updated} 条`);

if (DRY) {
  console.log('[story-text] --dry 模式，未写入');
} else {
  fs.writeFileSync(ZH, JSON.stringify(zh, null, 2) + '\n', 'utf8');
  fs.writeFileSync(EN, JSON.stringify(en, null, 2) + '\n', 'utf8');
  console.log(`[story-text] ✓ 已写入（zh-CN ${Object.keys(zh).length} 条 / en ${Object.keys(en).length} 条）`);
}
