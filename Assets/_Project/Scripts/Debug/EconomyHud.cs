using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// Economy debug view (M.5b): balance, active contract and fee, promotion
    /// streak, owned upgrades and the last income breakdown. [P] adds
    /// 1.000 ₺; [J] queues the promotion offer now (Tier 2 flow without
    /// playing three matches). M.8.5b: season line (matches, average, done,
    /// card pending); [N] ends the season now. Hidden with the other debug views by [F6].
    /// </summary>
    public sealed class EconomyHud : MonoBehaviour
    {
        [SerializeField] private EconomyController _economy;
        [SerializeField] private ContractController _contracts;
        [SerializeField] private SeasonController _season;
        [SerializeField] private int _debugMoneyAmount = 1000;

        private string _note = "";

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || _economy == null)
            {
                return;
            }
            if (keyboard.pKey.wasPressedThisFrame)
            {
                _economy.DebugAddMoney(_debugMoneyAmount);
                _note = $"[P] {Money.FormatSigned(_debugMoneyAmount)}";
            }
            if (keyboard.nKey.wasPressedThisFrame && _season != null)
            {
                _note = _season.DebugCompleteNow()
                    ? "[N] sezon bitti (karne zaman akınca açılır)"
                    : "[N] sezon zaten bitti";
            }
            if (keyboard.jKey.wasPressedThisFrame)
            {
                _note = _economy.DebugQueuePromotion()
                    ? "[J] terfi teklifi kuyrukta (zaman akınca açılır)"
                    : "[J] terfi yok (sözleşmenin sonraki kademesi yok)";
            }
        }

        private void OnGUI()
        {
            if (DebugHudVisibility.Hidden || _economy == null)
            {
                return;
            }
            EconomyDelta d = _economy.LastDelta;
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;

            string contractLine = contract != null
                ? $"Sözleşme: {contract.clubName} · K{contract.Tier} · maç başı {Money.Format(contract.baseMatchFee)}"
                : "Sözleşme: yok";
            string streak = d.PromotionRequired > 0
                ? $"Terfi serisi {d.PromotionStreak}/{d.PromotionRequired} ({InspectionGradeText.ToLabel(d.PromotionMinGrade)}+) → {d.NextClubName} K{d.NextTier}"
                : "Terfi: yok (son kademe)";
            if (_contracts != null && _contracts.HasQueuedOffer)
            {
                streak += " · teklif kuyrukta";
            }
            string income = _economy.HasIncome
                ? $"Son gelir Gün {_economy.LastIncome.Day}: {Money.Format(_economy.LastIncome.IncomeBaseFee)} × " +
                  $"{Money.FormatMultiplier(_economy.LastIncome.IncomeMultiplier)} ({InspectionGradeText.ToLabel(_economy.LastIncome.IncomeGrade)}) = " +
                  $"{Money.FormatSigned(_economy.LastIncome.Change)}"
                : "Son gelir: henüz maç yok";

            string season = _season != null ? SeasonLine(_season.Ledger) : "Sezon: —";

            var box = new Rect(Screen.width - 568f, 224f, 560f, 132f);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width - 16f, 20f),
                $"Ekonomi  bakiye {Money.Format(d.Balance)}  ·  sahip: {Owned(d.OwnedMask)}   [P] +para  [J] terfi");
            GUI.Label(new Rect(box.x + 8f, box.y + 26f, box.width - 16f, 20f), contractLine);
            GUI.Label(new Rect(box.x + 8f, box.y + 48f, box.width - 16f, 20f), streak);
            GUI.Label(new Rect(box.x + 8f, box.y + 70f, box.width - 16f, 20f), income);
            GUI.Label(new Rect(box.x + 8f, box.y + 90f, box.width - 16f, 20f), season);
            GUI.Label(new Rect(box.x + 8f, box.y + 110f, box.width - 16f, 20f), _note);
        }

        private static string SeasonLine(SeasonLedger s)
        {
            string line = $"Sezon: {s.Matches.Count} maç · ort. {s.AverageScore:F1} · gelir {Money.Format(s.TotalIncome)}";
            if (s.PromotionDay > 0)
            {
                line += $" · terfi Gün {s.PromotionDay}";
            }
            line += s.Completed ? $" · BİTTİ Gün {s.CompletedDay}{(s.ScreenPending ? " (karne bekliyor)" : "")}" : "";
            if (s.PartialLog)
            {
                line += " · eski kayıt";
            }
            return line + "   [N] bitir";
        }

        private string Owned(int mask)
        {
            ShopCatalogSO catalog = _economy.Catalog;
            if (catalog == null || mask == 0)
            {
                return "-";
            }
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < catalog.Count && i < 31; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    if (sb.Length > 0)
                    {
                        sb.Append(", ");
                    }
                    sb.Append(catalog.Get(i).displayName);
                }
            }
            return sb.ToString();
        }
    }
}
