using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A calendar on the wall showing how many days have passed, and the rent due at the end of today, from the DayCycle.
    /// While anything is in a TrashZone, the trash fee for it is shown next to the rent.
    /// </summary>
    public class WallCalendar : MonoBehaviour
    {
        [Tooltip("The calendar's text. Found in the children if left empty")]
        public TMP_Text Text;
        [Tooltip("{passed} is the days passed since the game started (0 on the first day), {day} is today's number (1 on the first day), " +
                 "{rent} is the Rent Line (or No Rent Line when none is due tonight)")]
        [TextArea(2, 6)] public string Format = "<size=40%>DAYS PASSED</size>\n{passed}\n{rent}";
        [Tooltip("Put in for {rent} when rent is due at the end of today. {amount} is the rent, like $120.00 " +
                 "(or the Rent With Trash amount while there's trash to be taken out)")]
        [TextArea(1, 3)] public string RentLine = "<size=30%>RENT DUE TONIGHT</size>\n<size=50%>{amount}</size>";
        [Tooltip("Put in for {rent} when no rent is due tonight (when rent isn't every day)")]
        [TextArea(1, 3)] public string NoRentLine = "<size=30%>NO RENT TONIGHT</size>";

        [Header("Trash")]
        [Tooltip("Used for {amount} in the Rent Line while there's trash in a trash zone. {rent} is the rent, {trash} is the trash fee")]
        public string RentWithTrash = "{rent} + {trash}";
        [Tooltip("Put in for {rent} when there's trash but no rent due tonight. {trash} is the trash fee")]
        [TextArea(1, 3)] public string TrashOnlyLine = "<size=30%>TRASH FEE TONIGHT</size>\n<size=50%>{trash}</size>";

        private DayCycle _days;

        private void Start()
        {
            if (Text == null) Text = GetComponentInChildren<TMP_Text>(true);
            _days = DayCycle.Instance != null ? DayCycle.Instance : FindFirstObjectByType<DayCycle>();

            if (_days == null)
            {
                Debug.LogWarning("WallCalendar: there's no DayCycle in the scene, so it can't count days.", this);
                return;
            }

            _days.OnDayChanged += Show;
            _days.OnApartmentChanged += RentChanged;
            TrashZone.OnTotalCostChanged += TrashChanged;
            Show(_days.DaysPassed);
        }

        private void OnDestroy()
        {
            if (_days != null)
            {
                _days.OnDayChanged -= Show;
                _days.OnApartmentChanged -= RentChanged;
            }
            TrashZone.OnTotalCostChanged -= TrashChanged;
        }

        private void RentChanged() => Show(_days.DaysPassed);

        private void TrashChanged(float total)
        {
            if (_days != null) Show(_days.DaysPassed);
        }

        private void Show(int passed)
        {
            if (Text == null) return;
            float rent = _days != null ? _days.RentDueTonight : 0.0f;
            float trash = TrashZone.TotalCost;

            string rentLine;
            if (rent > 0.0f)
            {
                string amount = trash > 0.0f
                    ? RentWithTrash.Replace("{rent}", PlayerStats.Dollars(rent)).Replace("{trash}", PlayerStats.Dollars(trash))
                    : PlayerStats.Dollars(rent);
                rentLine = RentLine.Replace("{amount}", amount);
            }
            else if (trash > 0.0f) rentLine = TrashOnlyLine.Replace("{trash}", PlayerStats.Dollars(trash));
            else rentLine = NoRentLine;

            Text.text = Format
                .Replace("{passed}", passed.ToString())
                .Replace("{day}", (passed + 1).ToString())
                .Replace("{rent}", rentLine);
        }
    }
}
