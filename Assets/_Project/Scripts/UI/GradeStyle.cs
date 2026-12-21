using Greenkeeper.Core;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// ART_DIRECTION §7 status scale for grades (shared by the report card
    /// and the season card): A+/A/B good, C/D warning, F bad. USS classes
    /// grade--good / --warn / --bad (ReportCard.uss).
    /// </summary>
    public static class GradeStyle
    {
        public const string Good = "grade--good";
        public const string Warn = "grade--warn";
        public const string Bad = "grade--bad";

        public static string ClassFor(InspectionGrade grade) =>
            grade <= InspectionGrade.B ? Good : grade <= InspectionGrade.D ? Warn : Bad;

        public static void Apply(VisualElement element, InspectionGrade grade)
        {
            Clear(element);
            element.AddToClassList(ClassFor(grade));
        }

        public static void Clear(VisualElement element)
        {
            element.RemoveFromClassList(Good);
            element.RemoveFromClassList(Warn);
            element.RemoveFromClassList(Bad);
        }
    }
}
