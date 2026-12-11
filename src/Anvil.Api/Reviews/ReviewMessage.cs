using System.Text;

namespace Anvil.Api.Reviews;

// What Claude reads: each comment with the file, line and code it is about, then the comments on the whole.
public static class ReviewMessage
{
    public const int MaxLength = 16 * 1024;

    public static string Compose(IReadOnlyList<ReviewComment> comments)
    {
        var message = new StringBuilder("Review of your changes:\n");
        var onFiles = comments.Where(comment => comment.Path is not null).ToList();
        for (var index = 0; index < onFiles.Count; index++)
        {
            var comment = onFiles[index];
            message.Append('\n').Append(index + 1).Append(". ").Append(comment.Path);
            if (comment.Line is { } line)
            {
                message.Append(comment.IsRemovedLine ? ", removed line " : ", line ").Append(line);
            }

            if (!string.IsNullOrWhiteSpace(comment.Code))
            {
                message.Append(": `").Append(comment.Code.Trim()).Append('`');
            }

            message.Append('\n').Append(Indent(comment.Text)).Append('\n');
        }

        var overall = comments.Where(comment => comment.Path is null).Select(comment => comment.Text.Trim()).ToList();
        if (overall.Count > 0)
        {
            message.Append(onFiles.Count > 0 ? "\nOverall:\n" : "\n").AppendJoin("\n\n", overall).Append('\n');
        }

        return message.ToString().TrimEnd();
    }

    private static string Indent(string text) =>
        string.Join('\n', text.Trim().Split('\n').Select(line => $"   {line.TrimEnd()}"));
}
