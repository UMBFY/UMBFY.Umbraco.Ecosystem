namespace UMBFY.Ecosystem.Domain.Enums;

public enum CommercialOutboxStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3,
    DeadLetter = 4,
}
