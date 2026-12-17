# 15. Зафиксированная стратегия Higher-0.30

В [SkipStrategy.cs](../../CsTask.Student/SkipStrategy.cs) остался один класс
`CsTask.Student.SkipStrategy`. Алгоритм совпадает с [опытом 14](14-field-size.md).
Убраны MyStrategy1 и её генератор случайных чисел. Интерфейс ISkipStrategy вынесен
в отдельный файл. Локальный сервис создаёт один экземпляр стратегии на семестр.

Для сдачи подготовлен [отдельный проект](../../CsTask.Higher030/CsTask.Higher030.csproj).
Он содержит копию SkipStrategy.cs и определения двух интерфейсов и Subject в Contracts.cs.
Пакеты NuGet, ссылки на проекты и код быстрого движка в него не входят.
Если раннер предоставляет собственную сборку контрактов, нужно использовать её типы
вместо локальных объявлений. Официальный раннер для проверки недоступен.

## Проверки в Release

CsTask.Student, CsTask.Higher030 и распакованная копия проекта собраны на .NET 10
без ошибок и предупреждений. Исходники стратегии в сервисе и архиве побайтно совпали.
SHA-256 файла SkipStrategy.cs равен
`35D3D331295EB974E874BB5246A7C82D5F3DC30166EE89C42A216A739FC4D132`.

На FastEngine использована последовательность семян из Random(184395).

| Проверка | Семестры | Дни | Среднее | Вылеты | Время, с |
|---|---:|---:|---:|---:|---:|
| Только архивная версия | 1 000 | 98 477 | 344,3720 | 17 | 0,618 |
| Сверка с прототипом при двух нумерациях | 10 000 | 986 460 | 344,1445 | 152 | 9,690 |

Во второй строке на каждом шаге проверены решения из архива при отсчёте дней
с нуля и с единицы относительно TopTenStrategy. Расхождений нет. Первые 1000
семестров входят в обе строки. Время первой строки включает локальную симуляцию
без сетевых запросов и задержек сервиса. Баллы одной серии зависят от seed.

## Сборка и упаковка из корня репозитория

~~~powershell
dotnet build CsTask.Student/CsTask.Student.csproj -c Release
dotnet build CsTask.Higher030/CsTask.Higher030.csproj -c Release
Get-FileHash CsTask.Student/SkipStrategy.cs, CsTask.Higher030/SkipStrategy.cs
New-Item -ItemType Directory -Force -Path CsTask.StrategyLab/bin | Out-Null
Compress-Archive -LiteralPath 'CsTask.Higher030/CsTask.Higher030.csproj','CsTask.Higher030/SkipStrategy.cs','CsTask.Higher030/Contracts.cs' -DestinationPath 'CsTask.StrategyLab/bin/Higher-0.30.zip' -Force
~~~
