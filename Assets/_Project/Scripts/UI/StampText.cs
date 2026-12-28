using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Report card stamp wording (M.9-UI), from the ART_DIRECTION §7 status
    /// class of the grade: good → ONAYLANDI, warning → ŞARTLI, bad →
    /// YETERSİZ. Presentation only — the grade decides nothing here.
    /// </summary>
    public static class StampText
    {
        public const string Approved = "ONAYLANDI";
        public const string Conditional = "ŞARTLI";
        public const string Insufficient = "YETERSİZ";

        public static string For(InspectionGrade grade)
        {
            string cls = GradeStyle.ClassFor(grade);
            return cls == GradeStyle.Good ? Approved : cls == GradeStyle.Warn ? Conditional : Insufficient;
        }

        /// <summary>"89 / 100" on the stamp's lower arc.</summary>
        public static string Score(float score) => $"{InspectionGradeText.Points(score)} / 100";
    }
}
