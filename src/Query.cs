// 찾는 말 해석과 칸 안 하위 폴더 찾기. 시안의 parse/finder 와 같은 규칙이다.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace WDir
{
    /// 빈칸으로 나눈 말이 모두 든 이름. * 는 아무 글자, ? 는 한 글자, "두 낱말", -말 과 -(말 말) 은 이름이나 폴더에 든 것을 뺀다.
    public sealed class Query
    {
        public sealed class Term
        {
            public string Text, Wild;   // Wild 는 * 나 ? 가 든 말(소문자)
            public bool In(string s) { return Wild != null ? Like(s, Wild) : s.IndexOf(Text, StringComparison.OrdinalIgnoreCase) >= 0; }
        }
        public readonly List<Term> Yes = new List<Term>(), No = new List<Term>();
        public string Bright = "";          // 이름에서 밝게 칠할 글자
        public bool Empty { get { return Yes.Count == 0 && No.Count == 0; } }

        /// * 와 ? 맞추기. 되짚을 자리를 하나만 기억해서 별표가 많아도 오래 걸리지 않는다.
        static bool Like(string s, string w)
        {
            int i = 0, j = 0, star = -1, back = 0;
            while (i < s.Length)
            {
                if (j < w.Length && w[j] == '*') { star = j++; back = i; }
                else if (j < w.Length && (w[j] == '?' || w[j] == char.ToLowerInvariant(s[i]))) { i++; j++; }
                else if (star >= 0) { j = star + 1; i = ++back; }
                else return false;
            }
            while (j < w.Length && w[j] == '*') j++; return j == w.Length;
        }
        static Term One(string t)
        {
            var r = new Term { Text = t };
            if (t.IndexOfAny(new[] { '*', '?' }) >= 0)
                r.Wild = t.ToLowerInvariant();
            return r;
        }
        public Query(string q)
        {
            q = (q ?? "").Trim().Normalize(NormalizationForm.FormC);
            q = Regex.Replace(q, @"(^|\s)-\(([^)]*)\)?", m => { foreach (var w in Regex.Split(m.Groups[2].Value, @"[\s,]+")) if (w != "") No.Add(One(w)); return " "; });
            foreach (Match m in Regex.Matches(q, "(-?)\"([^\"]*)\"?|(\\S+)"))
            {
                string quoted = m.Groups[2].Value, w = m.Groups[3].Value;
                if (quoted != "") (m.Groups[1].Value == "-" ? No : Yes).Add(One(quoted));
                else if (w != "") { if (w[0] == '-') { if (w.Length > 1) No.Add(One(w.Substring(1))); } else Yes.Add(One(w)); }
            }
            if (Yes.Count > 0) foreach (var p in Yes[0].Text.Split('*', '?')) if (p != "") { Bright = p; break; }
        }
        /// rel 은 찾기 시작한 폴더부터의 폴더 길. 제외하는 말은 그 안의 폴더 이름에도 적용한다.
        public bool Ok(string name, string rel)
        {
            foreach (var t in Yes) if (!t.In(name)) return false;
            if (No.Count == 0) return true;
            foreach (var t in No) { if (t.In(name)) return false; if (!string.IsNullOrEmpty(rel)) foreach (var d in rel.Split('\\')) if (t.In(d)) return false; }
            return true;
        }
    }
}
