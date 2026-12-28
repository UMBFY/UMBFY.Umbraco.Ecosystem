using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// schema.org <c>FAQPage</c> for an Accordion / FAQ block (0.86), when the editor turns it on. Search engines read
/// the questions and answers; Google shows FAQ results only for some sites, but the markup stays valid for all.
/// </summary>
/// <remarks>Use it on one block per page: a page has one FAQPage.</remarks>
public static class FaqStructuredData
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// JSON-LD safe inside a script element ("&lt;" is escaped, so an answer can never close it); null when no item
    /// has both a question and an answer.
    /// </summary>
    public static string? Json(IEnumerable<FaqItem> items)
    {
        JsonArray questions = [];
        foreach (FaqItem item in items.Where(i => !string.IsNullOrWhiteSpace(i.Question) && !string.IsNullOrWhiteSpace(i.AnswerHtml)))
        {
            questions.Add(new JsonObject
            {
                ["@type"] = "Question",
                ["name"] = item.Question.Trim(),
                ["acceptedAnswer"] = new JsonObject
                {
                    ["@type"] = "Answer",
                    // Answers may hold basic HTML (links, lists, emphasis), which FAQPage allows.
                    ["text"] = MarketingMarkupRenderer.SanitizeBasicHtml(item.AnswerHtml).Trim(),
                },
            });
        }

        if (questions.Count == 0)
        {
            return null;
        }

        JsonObject json = new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "FAQPage",
            ["mainEntity"] = questions,
        };
        return json.ToJsonString(Options).Replace("<", "\\u003c", StringComparison.Ordinal);
    }
}
