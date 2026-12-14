// 글자 쳐서 이동: 칸에서 이름 첫 글자들을 치면 그 파일로 간다.
// 한글은 초성만 쳐도 되고(ㄱ → 계약서), 아직 치는 중인 글자도 맞춘다(겡 → 계약서: ㅇ 이 다음 글자 첫소리일 수 있다).
using System.Collections.Generic;
using System.Linq;

namespace WDir
{
    public static class Han
    {
        const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        const string Jong = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
        /// 겹받침 = 앞 받침 번호 + 뒤에 올 첫소리
        static readonly Dictionary<int, KeyValuePair<int, char>> Two = new Dictionary<int, KeyValuePair<int, char>> { { 3, P(1, 'ㅅ') }, { 5, P(4, 'ㅈ') }, { 6, P(4, 'ㅎ') }, { 9, P(8, 'ㄱ') }, { 10, P(8, 'ㅁ') }, { 11, P(8, 'ㅂ') }, { 12, P(8, 'ㅅ') }, { 13, P(8, 'ㅌ') }, { 14, P(8, 'ㅍ') }, { 15, P(8, 'ㅎ') }, { 18, P(17, 'ㅅ') } };
        static KeyValuePair<int, char> P(int a, char b) { return new KeyValuePair<int, char>(a, b); }
        /// 겹모음의 앞 모음(ㅘ → ㅗ). 없으면 -1
        static int Head(int v) { return v >= 9 && v <= 11 ? 8 : v >= 14 && v <= 16 ? 13 : v == 19 ? 18 : -1; }
        static bool Syl(char c) { return c >= '가' && c <= '힣'; }
        static int C(char c) { return (c - 0xAC00) / 588; }
        static int V(char c) { return (c - 0xAC00) % 588 / 28; }
        static int J(char c) { return (c - 0xAC00) % 28; }
        static bool ChoIs(char a, char jamo) { return Syl(a) && Cho[C(a)] == jamo; }

        /// 이름이 친 글자로 시작하는지
        public static bool Starts(string name, string q)
        {
            name = name.ToLowerInvariant(); q = q.ToLowerInvariant(); if (q.Length == 0 || q.Length > name.Length) return false;
            for (int i = 0; i < q.Length; i++)
            {
                char a = name[i], b = q[i]; if (a == b) continue;
                if (Cho.IndexOf(b) >= 0 && ChoIs(a, b)) continue;
                if (i < q.Length - 1 || !Syl(a) || !Syl(b) || C(a) != C(b)) return false;
                // 마지막 글자는 아직 치는 중일 수 있다
                int va = V(a), vb = V(b), ja = J(a), jb = J(b); char next = i + 1 < name.Length ? name[i + 1] : '\0'; KeyValuePair<int, char> t;
                if (jb == 0) return va == vb || Head(va) == vb;
                if (va != vb) return false;
                if (ja == 0) return ChoIs(next, Jong[jb]);
                if (Two.TryGetValue(ja, out t) && t.Key == jb) return true;
                if (Two.TryGetValue(jb, out t) && t.Key == ja) return ChoIs(next, t.Value);
                return false;
            }
            return true;
        }
    }

    public static class TypeTo
    {
        /// 목록에서 친 글자로 시작하는 것. from 은 치기 시작할 때 골라져 있던 것:
        /// 한 글자만 쳤는데 그것도 맞으면 그 다음 것으로 넘어간다(윈도우 탐색기와 같다). 같은 글자를 이어 치면 차례로 넘어간다.
        public static string Find(IList<Entry> L, string from, string q)
        {
            q = q.TrimStart(); if (q == "" || L.Count == 0) return null;
            var hits = Enumerable.Range(0, L.Count).Where(i => Han.Starts(L[i].Show(), q)).ToList();
            if (hits.Count == 0 && q.Length > 1 && q.All(c => c == q[0])) { var one = Enumerable.Range(0, L.Count).Where(i => Han.Starts(L[i].Show(), q.Substring(0, 1))).ToList(); if (one.Count == 0) return null; int f0 = Index(L, from), s = one.FindIndex(i => i > f0); if (f0 < 0 || !Han.Starts(L[f0].Show(), q.Substring(0, 1))) s = 0; else if (s < 0) s = 0; return L[one[(s + q.Length - 1) % one.Count]].Path; }
            if (hits.Count == 0) return null;
            int f = Index(L, from); if (q.Length == 1 && f >= 0 && Han.Starts(L[f].Show(), q)) { int n = hits.FindIndex(i => i > f); return L[hits[n < 0 ? 0 : n]].Path; }
            return L[hits[0]].Path;
        }
        static int Index(IList<Entry> L, string p) { if (p == null) return -1; for (int i = 0; i < L.Count; i++) if (St.Eq(L[i].Path, p)) return i; return -1; }
    }
}
