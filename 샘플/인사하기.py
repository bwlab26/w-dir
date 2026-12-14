# 인자 없이도 되고, 이름을 주면 그 이름으로 인사한다.
# 예: 인사하기.py 민수
import sys

sys.stdout.reconfigure(encoding="utf-8")
name = " ".join(sys.argv[1:]) or "여러분"
print(f"안녕하세요, {name}!")
