# 10초 동안 1초마다 숫자를 센다. 멈추기를 시험할 때 쓴다.
import sys
import time

sys.stdout.reconfigure(encoding="utf-8")
for i in range(1, 11):
    print(f"{i} / 10", flush=True)
    time.sleep(1)
print("다 셌습니다.")
