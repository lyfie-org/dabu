namespace Dabu.Core.Imports.Formats;

public sealed record AlertLayout(IReadOnlyList<string> Senders, IReadOnlyList<AlertMessage> Messages)
{
    public bool IsFrom(string address) =>
        Senders.Any(sender => sender.StartsWith('@')
            ? address.EndsWith(sender, StringComparison.OrdinalIgnoreCase)
            : address.Equals(sender, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<string> Problems()
    {
        if (Senders.Count == 0 || Senders.Any(sender => !sender.Contains('@')))
        {
            yield return "alert.senders must list the addresses or @domains the bank sends alerts from";
        }

        if (Messages.Count == 0)
        {
            yield return "alert.messages must list at least one message";
        }

        foreach (var message in Messages)
        {
            if (message.Direction is not ("debit" or "credit"))
            {
                yield return "alert.messages direction must be \"debit\" or \"credit\"";
            }

            if (GroupsOf(message, out var compileError) is not { } groups)
            {
                yield return $"alert.messages pattern does not compile: {compileError}";
                continue;
            }

            foreach (var missing in AlertMessage.RequiredGroups.Where(group => !groups.Contains(group)))
            {
                yield return $"alert.messages pattern needs a group named {missing}";
            }
        }
    }

    private static string[]? GroupsOf(AlertMessage message, out string? error)
    {
        try
        {
            error = null;
            return message.Compile().GetGroupNames();
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
            return null;
        }
    }
}
