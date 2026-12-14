// 바꿀 수 있는 단축키. 기본값은 여기서 정하고, 사용자가 바꾼 것만 설정(keys)에 남는다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace WDir
{
    public sealed class Cmd { public string Id, Name, Def; public bool InText; public Action Run; }

    public static class KeyMap
    {
        public static List<Cmd> All = new List<Cmd>();
        static void Add(string id, string name, Key k, bool c, bool sh, bool alt, bool inText, Action run) { All.Add(new Cmd { Id = id, Name = name, Def = Gesture(k, c, sh, alt), InText = inText, Run = run }); }

        /// 명령 목록. 창이 뜰 때 한 번 만든다.
        public static void Init(MainWindow M)
        {
            All.Clear();
            Add("hunt", Tr._("PC 전체에서 찾기"), Key.F, true, true, false, true, () => { M.Q.Focus(); M.Q.SelectAll(); });
            Add("find", Tr._("선택한 칸의 폴더에서 찾기"), Key.F, true, false, false, true, () => { if (M.HuntOn) { M.Q.Focus(); M.Q.SelectAll(); } else { M.Active.Find.Focus(); M.Active.Find.SelectAll(); } });
            Add("addr", Tr._("주소 고치기"), Key.L, true, false, false, true, () => M.Active.EditAddr());
            Add("copy", Tr._("복사"), Key.C, true, false, false, false, () => M.Copy(false));
            Add("cut", Tr._("잘라내기"), Key.X, true, false, false, false, () => M.Copy(true));
            Add("paste", Tr._("붙여넣기"), Key.V, true, false, false, false, M.Paste);
            Add("undo", Tr._("되돌리기"), Key.Z, true, false, false, false, M.Undo);
            Add("all", Tr._("모두 선택"), Key.A, true, false, false, false, () => { if (M.Inbox.Sel.Count > 0) M.Inbox.All(); else if (M.HuntOn) M.Hunt.List.All(); else M.Active.List.All(); });
            Add("rename", Tr._("이름 바꾸기"), Key.F2, false, false, false, false, M.StartRename);
            Add("trash", Tr._("삭제 (휴지통)"), Key.Delete, false, false, false, false, M.Trash);
            Add("newdir", Tr._("새 폴더"), Key.N, true, true, false, true, M.NewFolder);
            Add("look", Tr._("미리 보기"), Key.Space, false, false, false, false, M.LookPicked);
            Add("up", Tr._("위 폴더 (칸의 ↑ 단추와 같음)"), Key.Back, false, false, false, false, () => { if (!M.HuntOn) M.Active.Up(); }); All[All.Count - 1].Def = ""; // Backspace 도 충돌이 심하다고 뺌(2026-12-14 사용자)
            Add("back", Tr._("뒤로 (칸의 ◀ 단추와 같음)"), Key.Left, false, false, true, true, () => M.Active.Back()); All[All.Count - 1].Def = ""; // Alt+← 는 정신없다고 빼기로 함(2026-12-14 사용자). 원하면 F1 에서 키를 정한다
            Add("reload", Tr._("새로 고침"), Key.F5, false, false, false, false, M.Reload5);
            Add("inbox", Tr._("새 파일 보기: 모니터링 폴더 (누를 때마다 다음 파일)"), Key.N, false, false, true, true, () => M.ShowSide("new"));
            Add("recent", Tr._("최근 문서 보기 (누를 때마다 다음 문서, Enter로 열기)"), Key.R, false, false, true, true, () => M.ShowSide("recent"));
            Add("sync", Tr._("사용 중인 프리셋을 지금 상태로 업데이트"), Key.S, true, false, false, true, M.SyncPre);
            Add("hid", Tr._("숨김 파일 보기"), Key.H, true, false, false, true, () => M.Flip("hid"));
            Add("ext", Tr._("확장자 보기"), Key.H, true, true, false, true, () => M.Flip("ext"));
            Key[] num = { Key.D1, Key.D2, Key.D3, Key.D4, Key.D6, Key.D7, Key.D8 }; string[] vs = { "xl", "lg", "md", "sm", "det", "tile", "cont" };
            for (int i = 0; i < vs.Length; i++) { string v = vs[i]; Add("view." + v, Tr._("보기: ") + Vw.Name(v), num[i], true, true, false, true, () => M.SetView(M.Active, v)); }
            Add("keys", Tr._("단축키 보기"), Key.F1, false, false, false, true, () => M.Dlg.Keys());
            Add("hide", Tr._("W-Dir 숨기기, 띄우기 (다른 프로그램을 쓰는 중에도)"), Key.Oem3, false, false, true, true, () => { });
        }
        public static Cmd Get(string id) { return All.FirstOrDefault(c => c.Id == id); }
        /// 지금 쓰는 키. 비워 둔 것은 ""
        public static string Of(string id) { string v; if (St.O.keys != null && St.O.keys.TryGetValue(id, out v)) return v ?? ""; var c = Get(id); return c == null ? "" : c.Def; }
        public static string Gesture(Key k, bool c, bool sh, bool alt) { return (c ? "Ctrl+" : "") + (sh ? "Shift+" : "") + (alt ? "Alt+" : "") + k; }
        public static Cmd Find(string g) { return All.FirstOrDefault(c => Of(c.Id) == g); }
        public static void Set(string id, string g) { var c = Get(id); if (c == null) return; if (St.O.keys == null) St.O.keys = new Dictionary<string, string>(); if (g == c.Def) St.O.keys.Remove(id); else St.O.keys[id] = g; }

        /// 화면에 보이는 글: "Ctrl Shift F"
        public static string Show(string g)
        {
            if (string.IsNullOrEmpty(g)) return ""; var p = g.Split('+'); string k = p[p.Length - 1];
            var nice = new Dictionary<string, string> { { "Oem3", "`" }, { "OemTilde", "`" }, { "Back", "Backspace" }, { "Return", "Enter" }, { "Next", "PageDown" }, { "Prior", "PageUp" }, { "OemMinus", "-" }, { "OemPlus", "=" }, { "OemComma", "," }, { "OemPeriod", "." }, { "Oem2", "/" }, { "OemQuestion", "/" }, { "Oem1", ";" }, { "OemSemicolon", ";" }, { "Oem5", "\\" }, { "OemPipe", "\\" }, { "Oem7", "'" }, { "OemQuotes", "'" }, { "Oem4", "[" }, { "OemOpenBrackets", "[" }, { "Oem6", "]" }, { "OemCloseBrackets", "]" }, { "Capital", "CapsLock" }, { "Left", "←" }, { "Right", "→" }, { "Up", "↑" }, { "Down", "↓" } };
            string n; if (nice.TryGetValue(k, out n)) k = n; else if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) k = k.Substring(1); else if (k.StartsWith("NumPad")) k = Tr._("숫자판 ") + k.Substring(6);
            p[p.Length - 1] = k; return string.Join(" ", p);
        }
        public static string ShowId(string id) { return Show(Of(id)); }
        public static bool Lone(Key k) { return k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LWin || k == Key.RWin || k == Key.System || k == Key.ImeProcessed || k == Key.None || k == Key.HangulMode || k == Key.HanjaMode || k == Key.ImeConvert || k == Key.ImeNonConvert; }
        /// W-Dir 가 따로 쓰는 키라 고를 수 없으면 그 쓰임
        public static string Fixed(Key k, bool c, bool sh, bool alt)
        {
            bool dig = k >= Key.D1 && k <= Key.D9 || k >= Key.NumPad1 && k <= Key.NumPad9; bool arrow = k == Key.Left || k == Key.Right || k == Key.Up || k == Key.Down;
            if (dig) return alt ? Tr._("프리셋 불러오기") : c ? Tr._("그 번호 칸 고르기") : Tr._("글자 쳐서 이동"); if (arrow && !alt) return Tr._("파일 사이 옮겨 다니기");
            if (k == Key.Tab) return Tr._("칸 고르기"); if (k == Key.Enter || k == Key.Escape) return Tr._("열기, 닫기"); if (!c && !alt && (k == Key.Home || k == Key.End || k == Key.PageUp || k == Key.PageDown)) return Tr._("파일 사이 옮겨 다니기"); if (alt && k == Key.F4) return Tr._("창 닫기"); if (!c && !alt && k >= Key.A && k <= Key.Z) return Tr._("글자 쳐서 이동");
            return null;
        }
        /// 전역 키(RegisterHotKey)로 바꾸기
        public static bool Hot(string g, out uint mod, out uint vk)
        {
            mod = 0; vk = 0; if (string.IsNullOrEmpty(g)) return false; var p = g.Split('+'); Key k; if (!Enum.TryParse(p[p.Length - 1], out k)) return false;
            foreach (var m in p.Take(p.Length - 1)) mod |= m == "Alt" ? 1u : m == "Ctrl" ? 2u : m == "Shift" ? 4u : 0u; vk = (uint)KeyInterop.VirtualKeyFromKey(k); return vk != 0;
        }
    }
}
