namespace Loyalty.Core.Enums;

// Числа являются частью формата БД: после первой миграции не перенумеровывать.
public enum TransactionType
{
    Earn = 1,
    Redeem = 2,
    Correction = 3,
    Cancellation = 4,
    Expiration = 5,
    WelcomeGift = 6,
    BirthdayGift = 7
}
