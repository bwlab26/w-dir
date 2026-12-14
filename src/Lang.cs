// 화면 글 언어. 코드에는 한글을 그대로 쓰고 Tr._("한글") 로 감싸면, 영어일 때 LangEn.cs 의 표에서 찾아 바꾼다.
// 표에 없는 글은 한글 그대로 나온다. 언어는 켤 때 한 번 정하고, 설정에서 바꾸면 다시 시작한다.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace WDir
{
    public static partial class Tr
    {
        public static bool En;
        /// "" 는 윈도우 표시 언어를 따른다(한국어면 한국어, 아니면 영어)
        public static void Set(string lang)
        {
            if (lang == "ko") En = false; else if (lang == "en") En = true;
            else { string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; En = c != "ko"; }
        }
        public static string _(string ko) { if (!En || ko == null) return ko; string e; return Map.TryGetValue(ko, out e) ? e : ko; }
        /// 낱말 순서가 다른 문장: 한글 틀과 영어 틀을 같이 준다. {0} {1} 자리에 값이 들어간다.
        public static string F(string ko, string en, params object[] a) { return string.Format(En ? en : ko, a); }
        static Dictionary<string, string> map; static Dictionary<string, string> Map { get { return map ?? (map = Build()); } }
        static Dictionary<string, string> Build() { var d = new Dictionary<string, string>(StringComparer.Ordinal); for (int i = 0; i + 1 < Pairs.Length; i += 2) d[Pairs[i]] = Pairs[i + 1]; return d; }
    }
}
