# 영어 표 빠짐 확인: src 안의 Tr._("…") 글 중 src\LangEn.cs 표에 없는 것을 보여 준다.
# 쓰는 법: python 도구\lang_check.py   (빠진 것이 없으면 "빠진 글 없음")
import glob, os, re, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
src = os.path.join(root, 'src')
pairs = re.findall(r'^\s*"((?:[^"\\]|\\.)*)",\s*"(?:[^"\\]|\\.)*",\s*$', open(os.path.join(src, 'LangEn.cs'), encoding='utf-8').read(), re.M)
have = set(pairs)
miss = {}
for f in glob.glob(os.path.join(src, '*.cs')):
    if os.path.basename(f) in ('Lang.cs', 'LangEn.cs'): continue
    for i, line in enumerate(open(f, encoding='utf-8'), 1):
        for m in re.finditer(r'Tr\._\("((?:[^"\\]|\\.)*)"\)', line):
            if m.group(1) not in have: miss.setdefault(m.group(1), '%s:%d' % (os.path.basename(f), i))
out = sys.stdout.buffer
for k, at in sorted(miss.items(), key=lambda x: x[1]): out.write(('%s  %s\n' % (at, k)).encode('utf-8'))
out.write(('빠진 글 %d개\n' % len(miss) if miss else '빠진 글 없음\n').encode('utf-8'))
