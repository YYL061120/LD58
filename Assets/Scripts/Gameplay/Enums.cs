// Assets/Scripts/Gameplay/Enums.cs
namespace DebtJam
{
    public enum ActionType { None = 0, Call, SMS, Visit }

    public enum CaseOutcome { Pending, Collected, DeadEnd }

    // How a profile entry is shown: Unknown = unverified (grey), KnownTrue = confirmed, Fake = proven wrong (red).
    public enum FactState { Unknown, KnownTrue, Fake }
}
