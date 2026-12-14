// 버전은 여기 한 곳에서만 정한다. 고치기만 하면 끝자리, 기능을 더하거나 바꾸면 가운데 자리, 크게 바뀌면 앞자리를 올린다.
// 고친 내용은 "변경 기록.md"에 적는다.
using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyVersion(WDir.Ver.Num + ".0")]
[assembly: AssemblyFileVersion(WDir.Ver.Num + ".0")]
[assembly: AssemblyInformationalVersion(WDir.Ver.Num)]

namespace WDir
{
    public static class Ver
    {
        public const string Num = "1.5.0";
        /// 실행 파일을 만든 날
        public static string Built { get { try { return File.GetLastWriteTime(Assembly.GetExecutingAssembly().Location).ToString("yyyy-MM-dd"); } catch { return ""; } } }
    }
}
