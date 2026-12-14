# 받은 인자를 그대로 보여 준다. 인자가 없으면 오류로 끝난다.
# 예: 인자_확인.py --월 12 "빈칸 있는 글"
import sys

sys.stdout.reconfigure(encoding="utf-8")
args = sys.argv[1:]
if not args:
    print("인자가 필요합니다. 예: --월 12")
    sys.exit(1)
for i, a in enumerate(args, 1):
    print(f"{i}번째 인자: {a}")
