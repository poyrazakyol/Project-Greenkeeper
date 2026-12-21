namespace Greenkeeper.UI
{
    /// <summary>
    /// Turkish upper case for the condensed caps of the new UI (M.9-UI).
    /// USS has no text-transform and the invariant culture maps i → I:
    /// "Yeşilvadi" must become "YEŞİLVADİ". Pure, EditMode tested.
    /// </summary>
    public static class TrText
    {
        public static string Upper(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? "";
            }
            return text.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
        }
    }
}
