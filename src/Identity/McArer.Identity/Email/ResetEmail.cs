using System.Net;

namespace McArer.Identity.Email;

public static class ResetEmail
{
    public static EmailMessage Build(string to, string link, string language)
    {
        var he = language == "he";
        var subject = he ? "איפוס סיסמה ל-McArer" : "Reset your McArer password";
        var intro = he ? "קיבלנו בקשה לאיפוס הסיסמה שלך ב-McArer." : "We received a request to reset your McArer password.";
        var action = he ? "לבחירת סיסמה חדשה:" : "To choose a new password:";
        var expiry = he ? "הקישור תקף לשעה אחת. אם לא ביקשת איפוס, אפשר להתעלם מהמייל." : "The link is valid for one hour. If you did not ask for this, ignore this email.";
        var text = $"{intro}\n{action}\n{link}\n\n{expiry}";
        var safe = WebUtility.HtmlEncode(link);
        var html = $"<html dir=\"{(he ? "rtl" : "ltr")}\" lang=\"{(he ? "he" : "en")}\"><body><p>{intro}</p><p>{action} <a href=\"{safe}\">{safe}</a></p><p>{expiry}</p></body></html>";
        return new(to, subject, text, html);
    }
}
