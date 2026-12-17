namespace Ledgerline.Application.Abstractions;

/// <summary>Who is making the request. <c>anonymous</c> until authentication lands (day 4).</summary>
public interface ICurrentUser
{
    string Id { get; }
}
