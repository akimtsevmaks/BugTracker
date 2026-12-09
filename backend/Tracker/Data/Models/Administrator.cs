namespace Tracker.Data.Models;

public sealed class Administrator : Account
{
    private Administrator() { }

    public Administrator(string login, string displayName) : base(login, displayName) { }
}