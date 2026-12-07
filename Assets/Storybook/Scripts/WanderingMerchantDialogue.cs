using UnityEngine;

namespace Storybook
{
    // One line per conversation. A matching situation line wins; otherwise the general lines are
    // shuffled and each is used once before any repeats.
    public sealed class WanderingMerchantDialogue : NpcDialogue
    {
        [Header("Situation lines (checked top to bottom)")]
        [SerializeField, TextArea] string soldOutLine;
        [SerializeField, TextArea] string lowHealthLine;
        [SerializeField, Range(0f, 1f)] float lowHealthFraction = .3f;
        [SerializeField, TextArea] string cannotAffordLine;
        [SerializeField, TextArea] string lastShopLine;
        [Header("General lines (shuffled, no repeats until all are used)")]
        [SerializeField, TextArea] string[] generalLines;

        // Shared across floors so the next shop continues the same rotation.
        static int[] order;
        static int next;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRotation()
        {
            order = null;
            next = 0;
        }

        readonly string[] single = new string[1];
        PalaceDungeon floor;
        PlayerHealth customer;
        ShopPedestalRow shop;

        protected override void Awake()
        {
            base.Awake();
            floor = GetComponentInParent<PalaceDungeon>();
            customer = FindAnyObjectByType<PlayerHealth>();
            shop = FindShop();
        }

        ShopPedestalRow FindShop()
        {
            for (var parent = transform.parent; parent != null; parent = parent.parent)
            {
                var row = parent.GetComponentInChildren<ShopPedestalRow>(true);
                if (row != null) return row;
            }
            return null;
        }

        protected override string[] SelectLines()
        {
            single[0] = SituationLine() ?? NextGeneralLine();
            return single[0] != null ? single : base.SelectLines();
        }

        string SituationLine()
        {
            if (shop != null && shop.AllProductsSold && !string.IsNullOrEmpty(soldOutLine)) return soldOutLine;
            if (customer != null && customer.MaxHP > 0f && customer.CurrentHP <= customer.MaxHP * lowHealthFraction &&
                !string.IsNullOrEmpty(lowHealthLine)) return lowHealthLine;
            if (shop != null && CheapestOffer(out int price) && customer != null && customer.StoryFragments < price &&
                !string.IsNullOrEmpty(cannotAffordLine)) return cannotAffordLine;
            // Floor 4 has no shop, so the third floor's shop is the last one of the run.
            if (floor != null && floor.Floor == PalaceDungeon.LastRegularFloor && !string.IsNullOrEmpty(lastShopLine))
                return lastShopLine;
            return null;
        }

        bool CheapestOffer(out int price)
        {
            price = int.MaxValue;
            foreach (var pedestal in shop.Pedestals)
                if (pedestal != null && !pedestal.IsSold && pedestal.Display != null)
                    price = Mathf.Min(price, pedestal.SalePrice);
            return price != int.MaxValue;
        }

        string NextGeneralLine()
        {
            if (generalLines == null || generalLines.Length == 0) return null;
            if (order == null || order.Length != generalLines.Length || next >= order.Length)
            {
                int last = order != null && order.Length == generalLines.Length && next > 0 ? order[next - 1] : -1;
                Shuffle(generalLines.Length);
                // Never start a new round with the line that just ended the previous one.
                if (order.Length > 1 && order[0] == last) (order[0], order[1]) = (order[1], order[0]);
                next = 0;
            }
            return generalLines[order[next++]];
        }

        static void Shuffle(int count)
        {
            order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }
    }
}
