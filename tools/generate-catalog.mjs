import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const outPath = path.resolve(__dirname, '..', 'actions', 'catalog.json');

const BUILTIN_SLOTS = [
  ['idle', 'daily', 'idle', '星穹待机', 'Starlight Idle'],
  ['greet', 'daily', 'greet', '元气招呼', 'Cheerful Greet'],
  ['thinking', 'work', 'thinking', '深度思考', 'Deep Thinking'],
  ['coding', 'work', 'coding', '狂飙敲码', 'Rapid Coding'],
  ['terminal', 'work', 'terminal', '终端脉冲', 'Terminal Pulse'],
  ['reading', 'work', 'reading', '星图检索', 'Star-Chart Reading'],
  ['working', 'work', 'working', '专注执行', 'Focused Working'],
  ['dancing', 'perform', 'dancing', '星律轻舞', 'Starlight Dance'],
  ['fireworks', 'perform', 'fireworks', '盛夏烟花', 'Summer Fireworks'],
  ['hotpot', 'daily', 'hotpot', '沸腾火锅', 'Bubbling Hotpot'],
  ['violin', 'perform', 'violin', '星弦小提琴', 'Star-String Violin'],
  ['coffee', 'daily', 'coffee', '漂浮咖啡', 'Antigravity Coffee'],
  ['celebrate', 'perform', 'celebrate', '完工撒花', 'Victory Confetti'],
  ['oops', 'work', 'oops', '抓虫救急', 'Bug Panic'],
  ['sleepy', 'daily', 'sleepy', '微醺打盹', 'Starry Doze'],
  ['star_gaze', 'daily', 'star_gaze', '仰望星穹', 'Stargazing'],
  ['pat_happy', 'daily', 'pat_happy', '摸头开心', 'Happy Headpat'],
  ['wink_heart', 'perform', 'wink_heart', '异瞳放电', 'Heterochromia Wink'],
  ['crystal_cast', 'perform', 'crystal_cast', '碎镜咏唱', 'Prism Spellcast'],
  ['music_hum', 'perform', 'music_hum', '轻哼小曲', 'Gentle Humming'],
  ['stretch', 'daily', 'stretch', '猫咪伸懒腰', 'Cat Stretch'],
  ['debug_hunt', 'work', 'coding', '激光抓虫', 'Laser Bug Hunt'],
  ['tea_break', 'daily', 'coffee', '下午茶歇', 'Afternoon Tea'],
  ['night_watch', 'work', 'star_gaze', '深夜陪写', 'Late-Night Companion'],
];

const EXTRA_THEMES = [
  ['git_commit', 'work', 'celebrate', '提交封印', 'Git Commit Seal'],
  ['code_review', 'work', 'reading', '代码审阅', 'Code Review'],
  ['refactor_spin', 'work', 'thinking', '重构旋风', 'Refactor Spin'],
  ['unit_pass', 'work', 'celebrate', '绿灯全过', 'All Tests Green'],
  ['build_wait', 'work', 'coffee', '等待编译', 'Waiting on Build'],
  ['doc_write', 'work', 'coding', '撰写文档', 'Writing Docs'],
  ['api_ping', 'work', 'terminal', '接口探针', 'API Probe'],
  ['context_compact', 'work', 'crystal_cast', '记忆压缩', 'Memory Compact'],
  ['brainstorm_spark', 'work', 'thinking', '灵感迸发', 'Brainstorm Spark'],
  ['deploy_launch', 'work', 'fireworks', '点火发布', 'Deploy Launch'],
  ['piano_solo', 'perform', 'music_hum', '月光钢琴', 'Moonlight Piano'],
  ['idol_pose', 'perform', 'wink_heart', '偶像定格', 'Idol Pose'],
  ['magic_wand', 'perform', 'crystal_cast', '星杖挥舞', 'Star Wand Wave'],
  ['ribbon_twirl', 'perform', 'dancing', '彩带回旋', 'Ribbon Twirl'],
  ['drum_beat', 'perform', 'dancing', '节拍鼓点', 'Rhythm Drum'],
  ['snow_globe', 'perform', 'star_gaze', '落雪水晶', 'Snow Crystal'],
  ['aurora_wave', 'perform', 'crystal_cast', '极光漫舞', 'Aurora Wave'],
  ['meteor_wish', 'perform', 'star_gaze', '流星许愿', 'Meteor Wish'],
  ['bubble_blow', 'perform', 'music_hum', '幻彩吹泡', 'Prism Bubbles'],
  ['prism_shatter', 'perform', 'fireworks', '碎镜绽放', 'Shattered Bloom'],
  ['boba_sip', 'daily', 'coffee', '珍珠奶茶', 'Boba Milk Tea'],
  ['ramen_slurp', 'daily', 'hotpot', '深夜拉面', 'Midnight Ramen'],
  ['cat_yarn', 'daily', 'pat_happy', '扑毛线球', 'Chasing Yarn'],
  ['umbrella_rain', 'daily', 'star_gaze', '听雨撑伞', 'Rainy Umbrella'],
  ['book_flip', 'daily', 'reading', '枕边夜读', 'Bedside Book'],
  ['cookie_munch', 'daily', 'pat_happy', '偷吃曲奇', 'Cookie Munch'],
  ['tail_groom', 'daily', 'stretch', '顺毛理尾', 'Tail Grooming'],
  ['ear_twitch', 'daily', 'idle', '猫耳轻颤', 'Ear Twitch'],
  ['paper_plane', 'daily', 'greet', '折纸飞机', 'Paper Airplane'],
  ['lantern_glow', 'daily', 'hotpot', '花灯祈福', 'Lantern Blessing'],
  ['spring_firecracker', 'perform', 'fireworks', '新春迎福', 'Lunar New Year'],
  ['sakura_breeze', 'perform', 'dancing', '樱吹雪舞', 'Sakura Breeze'],
  ['mid_autumn_moon', 'daily', 'star_gaze', '中秋赏月', 'Moon Festival'],
  ['halloween_candy', 'perform', 'wink_heart', '万圣糖果', 'Spooky Candy'],
  ['winter_scarf', 'daily', 'coffee', '冬日围巾', 'Winter Scarf'],
  ['birthday_cake', 'perform', 'celebrate', '生日烛光', 'Birthday Wishes'],
];

const slots = [];
for (let i = 0; i < BUILTIN_SLOTS.length; i++) {
  const [key, category, preset, zh, en] = BUILTIN_SLOTS[i];
  slots.push({
    id: slots.length + 1,
    key,
    category,
    mode: 'procedural',
    builtinActive: true,
    proceduralPreset: preset,
    spriteSheet: '',
    cols: 1,
    rows: 1,
    frameCount: 1,
    fps: 24,
    loop: true,
    names: { 'zh-CN': zh, en },
  });
}

for (let i = 0; i < EXTRA_THEMES.length; i++) {
  const [key, category, preset, zh, en] = EXTRA_THEMES[i];
  slots.push({
    id: slots.length + 1,
    key,
    category,
    mode: 'slot',
    builtinActive: false,
    proceduralPreset: preset,
    spriteSheet: '',
    cols: 1,
    rows: 1,
    frameCount: 1,
    fps: 24,
    loop: true,
    names: { 'zh-CN': zh, en },
  });
}

const fallbackPresets = ['dancing', 'crystal_cast', 'wink_heart', 'star_gaze', 'coding', 'music_hum'];
while (slots.length < 106) {
  const id = slots.length + 1;
  const customIdx = id - 60;
  const preset = fallbackPresets[id % fallbackPresets.length];
  slots.push({
    id,
    key: `custom_slot_${id}`,
    category: 'custom',
    mode: 'slot',
    builtinActive: false,
    proceduralPreset: preset,
    spriteSheet: '',
    cols: 1,
    rows: 1,
    frameCount: 1,
    fps: 24,
    loop: true,
    names: {
      'zh-CN': `原创扩展槽 #${String(customIdx).padStart(2, '0')}`,
      en: `Original Custom Slot #${String(customIdx).padStart(2, '0')}`,
    },
  });
}

fs.mkdirSync(path.dirname(outPath), { recursive: true });
fs.writeFileSync(outPath, JSON.stringify({ version: '2.0.0', slots }, null, 2) + '\n', 'utf8');
console.log(`Generated ${slots.length} slots at ${outPath}`);
