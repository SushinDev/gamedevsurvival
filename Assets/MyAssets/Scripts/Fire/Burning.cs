using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Added to an item while it's on fire. FireSystem.Ignite puts it on. When the time runs out, a rat dies into its dead
    /// body, an item that Can Be Bagged is destroyed, and anything else survives and can't catch fire again until tomorrow.
    /// Whatever a destroyed one leaves behind (a dead rat, what it'd turn into if shot) is on fire too.
    /// </summary>
    public class Burning : MonoBehaviour
    {
        /// <summary>Seconds of burning left.</summary>
        public float TimeLeft { get; private set; }
        public Item Item { get; private set; }

        /// <summary>The space it takes up in the world, updated a few times a second.</summary>
        public Bounds Area { get; private set; }

        private ParticleSystem _flames;
        private float _measureIn;
        private bool _done;

        public void Begin(float seconds)
        {
            Item = GetComponent<Item>();
            TimeLeft = seconds;
            Area = FireSystem.WorldBounds(Item);
            _flames = FireSystem.MakeFlames(Foot(), FireScale(), true);
        }

        // the fire stands on the bottom of the item
        private Vector3 Foot() => new Vector3(Area.center.x, Area.min.y, Area.center.z);

        // bigger things get a bigger fire
        private float FireScale()
        {
            Vector3 size = Area.size;
            return Mathf.Clamp(Mathf.Max(size.x, size.z, size.y * 0.6f) / 0.4f, 0.3f, 1.0f);
        }

        private void Update()
        {
            if (_done) return;

            _measureIn -= Time.deltaTime;
            if (_measureIn <= 0.0f)
            {
                _measureIn = 0.1f;
                Area = FireSystem.WorldBounds(Item);
            }

            if (_flames != null) _flames.transform.position = Foot();

            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0.0f) BurnOut();
        }

        private void BurnOut()
        {
            CritterBrain rat = GetComponent<CritterBrain>();
            bool isRat = rat != null && !rat.IsDead;

            if (isRat)
            {
                _done = true;
                // dies the usual way, into its dead body. the body is still on fire, and burns up like anything else
                // that can be thrown out
                TimeLeft = FireSystem.Settings.ItemBurnTime;
                rat.Die(Vector3.zero, true);
                return;
            }

            if (!Item.CanBeBagged)
            {
                Extinguish();
                return;
            }

            _done = true;

            // what it would turn into if shot, like a drink into its empty carton. that comes out on fire and burns in turn
            GameObject next = null;
            if (Item.BreaksWhenShot && !Item.InContainer) next = Item.BittenPrefab != null ? Item.BittenPrefab : Item.ReplacementPrefab;
            if (next != null && next.GetComponent<Item>() != null)
            {
                TimeLeft = FireSystem.Settings.ItemBurnTime;
                if (Item.SwapFor(next) != null) return;
            }
            // nothing left of it: the same puff as when shot, if it has one
            else if (next != null) Instantiate(next, transform.position, transform.rotation);

            PlaytestLog.Count("Burnt up " + Item.ItemName);
            FireSystem.LeaveBurnMark(Area, transform);
            FireSystem.Remove(Item);
        }

        /// <summary>Puts the fire out. Something that can't be thrown out still counts as burnt for today.</summary>
        public void Extinguish()
        {
            if (_done) return;
            _done = true;
            if (!Item.CanBeBagged) Item.BurnedOnDay = FireSystem.Today;
            enabled = false;
            Destroy(this);
        }

        private void OnEnable() { FireSystem.Add(this); }

        private void OnDisable()
        {
            FireSystem.Remove(this);
            if (_flames == null) return;

            FireSystem.PutOut(_flames);
            _flames = null;
        }
    }
}
