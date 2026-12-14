# 오늘 날짜와 이번 달에 남은 날을 보여 준다. 바꾸거나 지우는 것은 없다.
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$d = Get-Date
$left = [DateTime]::DaysInMonth($d.Year, $d.Month) - $d.Day
"오늘은 $($d.ToString('yyyy-MM-dd')) 입니다."
"이번 달은 $left 일 남았습니다."
