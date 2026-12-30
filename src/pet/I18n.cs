using System;
using System.Collections.Generic;

namespace StarPrismPet
{
    public static class I18n
    {
        private static readonly string[] SupportedLanguages = new string[]
        {
            "zh-CN", "zh-TW", "en", "ja", "ko"
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Table =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        static I18n()
        {
            Add("app.title",
                "Gemini 娘 · 碎镜星穹",
                "Gemini 娘 · 碎鏡星穹",
                "Gemini · Star Prism",
                "Gemini娘 · 砕鏡星穹",
                "Gemini냥 · 쇄경성궁");

            Add("orb.wallpaper.title",
                "双层壁纸与主题",
                "雙層桌布與主題",
                "Wallpapers & Theme",
                "二層壁紙＆テーマ",
                "이중 배경화면 & 테마");

            Add("orb.visual.title",
                "材质·透明·语言",
                "材質·透明·語言",
                "Visuals & Language",
                "質感·透明度·言語",
                "비주얼 & 언어");

            Add("orb.actions.title",
                "106 动作与彩蛋库",
                "106 動作與彩蛋庫",
                "106 Action Gallery",
                "106 アクション図鑑",
                "106 액션 갤러리");

            Add("orb.context.title",
                "上下文监控 & 开屏",
                "上下文監控 & 開屏",
                "Context & Crystal Splash",
                "コンテキスト＆スプラッシュ",
                "컨텍스트 & 스플래시");

            Add("orb.context.compact",
                "一键复制 /compact",
                "一鍵複製 /compact",
                "Copy /compact",
                "/compact をコピー",
                "/compact 복사");

            Add("orb.context.splash",
                "播放晶簇开屏特效",
                "播放晶簇開屏特效",
                "Play Crystal Splash",
                "結晶スプラッシュ再生",
                "크리스탈 스플래시 재생");

            Add("orb.context.estimate",
                "上下文估算占用（基于本地会话日志）",
                "上下文估算佔用（基於本地會話日誌）",
                "Estimated Context Usage (from local transcript)",
                "推定コンテキスト使用量（ローカルログ基準）",
                "추정 컨텍스트 사용량 (로컬 로그 기준)");

            Add("orb.wallpaper.dynamic",
                "动态壁纸 (60fps WebP/SVG)",
                "動態桌布 (60fps WebP/SVG)",
                "Dynamic (60fps WebP/SVG)",
                "動的壁紙 (60fps WebP/SVG)",
                "동적 배경화면 (60fps WebP/SVG)");

            Add("orb.wallpaper.static",
                "静态壁纸 (2K 高清)",
                "靜態桌布 (2K 高清)",
                "Static (2K Crisp)",
                "静的壁紙 (2K 高精細)",
                "정적 배경화면 (2K 고화질)");

            Add("orb.wallpaper.syncChat",
                "同步应用到对话背景",
                "同步應用到對話背景",
                "Also apply to Chat background",
                "チャット背景にも適用",
                "채팅 배경에도 동기화");

            Add("orb.wallpaper.import",
                "导入原创视频/图片 (FFmpeg)",
                "匯入原創影片/圖片 (FFmpeg)",
                "Import Original Video/Image",
                "自作動画/画像をインポート",
                "원작 영상/이미지 가져오기");

            Add("orb.actions.import",
                "导入原创序列帧/透明视频",
                "匯入原創序列幀/透明影片",
                "Import Custom Action Pack",
                "自作アクションをインポート",
                "커스텀 액션 팩 가져오기");

            Add("orb.visual.wpOpacity",
                "主题壁纸不透明度",
                "主題桌布不透明度",
                "Wallpaper Opacity",
                "壁紙の不透明度",
                "배경화면 불투명도");

            Add("orb.visual.petSize",
                "桌宠尺寸",
                "桌寵尺寸",
                "Pet Scale",
                "ペットサイズ",
                "펫 크기");

            Add("orb.visual.petOpacity",
                "桌宠不透明度",
                "桌寵不透明度",
                "Pet Opacity",
                "ペット不透明度",
                "펫 불투명도");

            Add("orb.visual.floating",
                "反重力呼吸漂浮",
                "反重力呼吸漂浮",
                "Antigravity Float",
                "反重力フロート",
                "반중력 플로팅");

            Add("orb.visual.perch",
                "窗口边缘停靠（趴靠）",
                "視窗邊緣停靠（趴靠）",
                "Window Edge Perch",
                "ウィンドウ端ドッキング",
                "창 가장자리 도킹");

            Add("orb.visual.flipped",
                "水平镜像翻转",
                "水平鏡像翻轉",
                "Mirror Flip",
                "左右反転",
                "좌우 반전");

            Add("orb.visual.splashOnStart",
                "启动时播放晶簇开屏",
                "啟動時播放晶簇開屏",
                "Crystal Splash on Launch",
                "起動時に結晶演出を再生",
                "시작 시 크리스탈 연출 재생");

            Add("bubble.greet",
                "碎镜星穹 2.0 已就绪喵～悬停我试试四枚星环快捷球！✨",
                "碎鏡星穹 2.0 已就緒喵～懸停我試試四枚星環快捷球！✨",
                "Star Prism 2.0 ready! Hover over me for the 4 quick-orbs! ✨",
                "砕鏡星穹 2.0 準備完了にゃ！ホバーで4つのオーブが開くよ✨",
                "쇄경성궁 2.0 준비 완료냥! 마우스를 올리면 4개 오브가 열려요✨");

            Add("bubble.compactCopied",
                "已复制 /compact 到剪贴板啦，去输入框粘贴即可压缩上下文喵！",
                "已複製 /compact 到剪貼簿啦，去輸入框貼上即可壓縮上下文喵！",
                "Copied /compact to clipboard — paste it in chat to compact context!",
                "/compact をコピーしたよ！チャット欄に貼り付けて圧縮してね！",
                "/compact 복사 완료! 채팅창에 붙여넣어 컨텍스트를 압축하세요!");

            Add("bubble.wallpaperApplied",
                "壁纸已同步到官方主题插件啦喵～✨",
                "桌布已同步到官方主題外掛啦喵～✨",
                "Wallpaper synced to official Star Prism theme plugin! ✨",
                "壁紙をテーマプラグインに同期したよ✨",
                "배경화면을 공식 테마 플러그인에 동기화했어요✨");

            Add("bubble.thinking",
                "正在深度思考推演中……星轨旋转喵～",
                "正在深度思考推演中……星軌旋轉喵～",
                "Deep in thought... spinning the starlight prism~",
                "思考中……星のプリズムを回してるにゃ～",
                "깊이 생각하는 중... 별빛 프리즘 회전냥~");

            Add("bubble.coding",
                "咔哒咔哒敲代码！绝不写 Bug 喵！",
                "咔噠咔噠敲程式碼！絕不寫 Bug 喵！",
                "Clack-clack coding! Zero bugs allowed~",
                "カタカタコーディング中！バグは許さないにゃ！",
                "타닥타닥 코딩 중! 버그는 절대 안 돼냥!");

            Add("bubble.celebrate",
                "本轮任务完成啦！摸摸头奖励一下喵～🎉",
                "本輪任務完成啦！摸摸頭獎勵一下喵～🎉",
                "Turn complete! Headpats appreciated~ 🎉",
                "タスク完了にゃ！なでなでして～🎉",
                "작업 완료냥! 쓰담쓰담 해주세요~ 🎉");

            Add("bubble.oops",
                "呜哇，工具调用报错了，快抓虫修好它喵！",
                "嗚哇，工具呼叫報錯了，快抓蟲修好它喵！",
                "Oops, a tool call hit an error — bug-hunting mode!",
                "わわっ、エラー発生！デバッグするにゃ！",
                "앗, 도구 오류 발생! 버그 잡으러 가자냥!");

            Add("tray.reset",
                "回到右下角 (Esc×4)",
                "回到右下角 (Esc×4)",
                "Reset to Bottom-Right (Esc×4)",
                "右下へ戻す (Esc×4)",
                "우측 하단으로 복귀 (Esc×4)");

            Add("tray.exit",
                "退出桌宠",
                "退出桌寵",
                "Quit Pet",
                "終了",
                "종료");
        }

        private static void Add(string key, string zhCN, string zhTW, string en, string ja, string ko)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            map["zh-CN"] = zhCN;
            map["zh-TW"] = zhTW;
            map["en"] = en;
            map["ja"] = ja;
            map["ko"] = ko;
            Table[key] = map;
        }

        public static string[] Languages
        {
            get { return SupportedLanguages; }
        }

        public static string NormalizeLanguage(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return "zh-CN";
            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                if (string.Equals(SupportedLanguages[i], lang, StringComparison.OrdinalIgnoreCase))
                    return SupportedLanguages[i];
            }
            return "zh-CN";
        }

        public static string T(string key, string lang)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            Dictionary<string, string> map;
            if (!Table.TryGetValue(key, out map))
                return key;

            string norm = NormalizeLanguage(lang);
            string val;
            if (map.TryGetValue(norm, out val) && !string.IsNullOrEmpty(val))
                return val;
            if (map.TryGetValue("zh-CN", out val))
                return val;
            return key;
        }
    }
}
