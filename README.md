# LoyaltyApp

[![build](https://github.com/rustamsuenov/LoyaltyApp/actions/workflows/build.yml/badge.svg)](https://github.com/rustamsuenov/LoyaltyApp/actions/workflows/build.yml)

Программа лояльности для небольшого магазина. Кассир находит покупателя по номеру телефона, начисляет бонусы с покупки или списывает их. Владелец настраивает правила, запускает акции и видит, кто давно не заходил.

Работает на одном компьютере с Windows, без интернета, сервера и абонентской платы. Данные хранятся локально в SQLite.

*English summary is [below](#english).*

![Экран кассира: баланс покупателя и история операций](docs/images/cashier.png)

<details>
<summary>Ещё скриншоты: аналитика и акции</summary>

![Бонусная аналитика за 30 дней](docs/images/analytics.png)

![Акции с повышенным начислением](docs/images/campaigns.png)

</details>

Данные на скриншотах вымышленные.

## Возможности

**Для кассира**

- поиск покупателя по телефону, имени или номеру карточки
- начисление и списание с клавиатуры: F2, F3, F4 для нового клиента
- баланс, ближайшее сгорание бонусов и история операций на одном экране

**Для владельца**

- процент начисления, лимит списания, срок жизни бонусов
- акции с множителем, подарки за регистрацию и ко дню рождения
- аналитика и группы: новые, активные и давно не заходившие покупатели
- сотрудники с отдельными правами и журнал действий
- название, логотип и цвета магазина
- резервные копии и восстановление

## Как это устроено

```
Loyalty.Wpf  →  Loyalty.Services  →  Loyalty.Data  →  Loyalty.Core
интерфейс       правила и права      SQLite, миграции   модели
(MVVM)
```

**Стек:** C# 14, .NET 10, WPF, Entity Framework Core, SQLite, CommunityToolkit.Mvvm, Serilog, xUnit v3.

Решения, на которых держится учёт бонусов:

- **Партии вместо одного числа.** Каждое начисление хранится отдельно со своим сроком. Списание сначала расходует то, что сгорит раньше.
- **История только дополняется.** Операцию нельзя изменить или удалить, можно создать отмену. Это проверяют и приложение, и триггеры SQLite.
- **Защита от двойной записи.** У операции есть уникальный ключ: повтор того же запроса вернёт прежний результат, а не начислит ещё раз.
- **Безопасное обновление базы.** Миграция идёт на копии, данные сверяются, и только потом файл заменяется.
- **Права проверяются в сервисах,** а не только скрытием кнопок. Пароли хранятся как PBKDF2-SHA256 с солью.

Подробно о правилах, округлении и сроках: [docs/TECHNICAL.md](docs/TECHNICAL.md).

## Сборка

Нужны Windows x64 и [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (версия указана в `global.json`).

```powershell
git clone https://github.com/rustamsuenov/LoyaltyApp.git
cd LoyaltyApp
dotnet build Loyalty.slnx -c Release
dotnet test --project tests/Loyalty.UnitTests/Loyalty.UnitTests.csproj -c Release
dotnet run --project src/Loyalty.Wpf
```

Один EXE-файл, которому не нужен установленный .NET:

```powershell
./Publish-Windows.ps1
```

Результат появится в `artifacts/win-x64/LoyaltyApp.exe`.

## Первый запуск

Программа попросит создать администратора, готового пароля нет. База появится в `%LocalAppData%\Loyalty\loyalty.db`, копии в папке `Backups` рядом. Копии стоит переносить на другой носитель.

## Ограничения

- Один компьютер и одна база. Общую сетевую папку для нескольких касс использовать нельзя.
- С кассовой программой не связана: сумму покупки вводит кассир, скидку он проводит в кассе отдельно.
- База не зашифрована. Доступ к ней защищает учётная запись Windows.
- EXE не подписан, поэтому Windows может показать предупреждение.
- Базы экспериментальной версии 1.3 с кассовым модулем не поддерживаются: программа откажется их открыть и ничего в них не изменит.

## Интеграция со своей системой

Начисление, списание и отмена собраны в `LoyaltyOperationService`. Этот класс не зависит от WPF, поэтому его можно вызывать из своего модуля кассы или сервиса. Передавайте уникальный `operationId` для каждой операции, чтобы повторный запрос не задвоил бонусы.

Нашли ошибку или есть идея, создайте issue. Изменения принимаются через pull request.

## Лицензия

[MIT](LICENSE): можно использовать, менять и встраивать, в том числе в коммерческие продукты, с сохранением указания автора. Сторонние библиотеки: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

При разработке использовались ИИ-ассистенты.

## English

LoyaltyApp is an offline loyalty programme for a small shop, built with C#, .NET 10, WPF, EF Core and SQLite. Cashiers find a customer by phone number and award or redeem points. The owner sets the rules, runs promotions, manages staff permissions and sees which customers have stopped coming. The interface is in Russian.

Points are stored in lots with their own expiry dates and spent earliest-expiry first. History is append-only, operations are idempotent, and database upgrades run on a verified copy. Released under the MIT License.
