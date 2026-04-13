using System.Collections.Generic;
using System.Linq;
using Exiled.API.Features;
using Exiled.API.Features.Items;
using Exiled.API.Features.Spawn;
using Exiled.CustomItems.API.Features;
using Exiled.Events.EventArgs.Player;
using MEC;

namespace MoreDrink
{
    public class TacticalBag : CustomItem
    {
        public override uint Id { get; set; } = 2088;
        public override string Name { get; set; } = "Тактический мешок";
        public override string Description { get; set; } = "Позволяет хранить до 5 предметов. Чтобы положить: используй (ЛКМ), чтобы достать: нажми T (выбросить).";
        public override float Weight { get; set; } = 1.2f;

        public override ItemType Type { get; set; } = ItemType.Medkit;
        public override SpawnProperties SpawnProperties { get; set; } = new SpawnProperties();

        public int MaxSlots { get; set; } = 5;
        public float RetrieveTime { get; set; } = 3f;

        private readonly HashSet<ItemType> _bannedItems = new HashSet<ItemType>()
        {
            ItemType.MicroHID,
            ItemType.GunSCP127,
            ItemType.SCP330,
        };

        private readonly Dictionary<Player, BagSession> _bags = new Dictionary<Player, BagSession>();

        protected override void SubscribeEvents()
        {
            Exiled.Events.Handlers.Player.UsingItem += OnUsingItem;
            Exiled.Events.Handlers.Player.DroppingItem += OnDroppingItem; 
            Exiled.Events.Handlers.Player.ChangingItem += OnChangingItem;
            Exiled.Events.Handlers.Player.Died += OnDied;
            Exiled.Events.Handlers.Player.Left += OnLeft;
            Exiled.Events.Handlers.Player.ChangingRole += OnChangingRole;
            base.SubscribeEvents();
        }

        protected override void UnsubscribeEvents()
        {
            Exiled.Events.Handlers.Player.UsingItem -= OnUsingItem;
            Exiled.Events.Handlers.Player.DroppingItem -= OnDroppingItem;
            Exiled.Events.Handlers.Player.ChangingItem -= OnChangingItem;
            Exiled.Events.Handlers.Player.Died -= OnDied;
            Exiled.Events.Handlers.Player.Left -= OnLeft;
            Exiled.Events.Handlers.Player.ChangingRole -= OnChangingRole;
            base.UnsubscribeEvents();
        }

        private void OnDroppingItem(DroppingItemEventArgs ev)
        {
            if (!Check(ev.Item)) 
                return;

            ev.IsAllowed = false; 

            BagSession bag = GetOrCreateBag(ev.Player);

            if (bag.IsBusy)
            {
                ev.Player.ShowHint("Мешок уже используется.", 2f);
                return;
            }

            if (bag.StoredItems.Count > 0)
            {
                TryRetrieveFirstItem(ev.Player, bag);
            }
            else
            {
                ev.Player.ShowHint("Мешок пуст.", 2f);
            }
        }

        private void OnUsingItem(UsingItemEventArgs ev)
        {
            if (!Check(ev.Item))
                return;

            ev.IsAllowed = false;

            Player player = ev.Player;
            BagSession bag = GetOrCreateBag(player);

            if (bag.IsBusy)
            {
                player.ShowHint("Мешок уже используется.", 2f);
                return;
            }

            if (bag.WaitingForStoreSelection)
            {
                bag.WaitingForStoreSelection = false;
                player.ShowHint("Складывание в мешок отменено.", 2f);
            }
            else
            {
                bag.WaitingForStoreSelection = true;
                player.ShowHint("Выбери предмет (переключись на него), чтобы положить в мешок.", 4f);
            }
        }

        private void OnChangingItem(ChangingItemEventArgs ev)
        {
            Player player = ev.Player;
            if (!_bags.TryGetValue(player, out BagSession bag) || !bag.WaitingForStoreSelection || bag.IsBusy)
                return;

            Item newItem = ev.Item;

            if (newItem == null)
            {
                bag.WaitingForStoreSelection = false;
                return;
            }

            if (Check(newItem)) return;

            TryStoreItem(player, bag, newItem);
        }

        private void TryStoreItem(Player player, BagSession bag, Item item)
        {
            if (bag.StoredItems.Count >= MaxSlots)
            {
                bag.WaitingForStoreSelection = false;
                player.ShowHint("Мешок заполнен.", 2f);
                return;
            }

            if (_bannedItems.Contains(item.Type))
            {
                player.ShowHint("Этот предмет нельзя положить в мешок.", 3f);
                return;
            }

            bag.StoredItems.Add(item.Type);
            bag.WaitingForStoreSelection = false;

            player.RemoveItem(item);
            player.ShowHint($"Предмет {item.Type} положен в мешок. [{bag.StoredItems.Count}/{MaxSlots}]", 3f);
        }

        private void TryRetrieveFirstItem(Player player, BagSession bag)
        {
            if (player.Items.Count >= 8)
            {
                player.ShowHint("Инвентарь заполнен.", 2f);
                return;
            }

            ItemType itemType = bag.StoredItems[0];
            bag.IsBusy = true;
            bag.RetrieveCoroutine = Timing.RunCoroutine(RetrieveCoroutine(player, bag, itemType));
        }

        private IEnumerator<float> RetrieveCoroutine(Player player, BagSession bag, ItemType itemType)
        {
            float timeLeft = RetrieveTime;
            while (timeLeft > 0f)
            {
                if (player == null || !player.IsAlive || player.CurrentItem == null || !Check(player.CurrentItem))
                {
                    bag.IsBusy = false;
                    yield break;
                }

                player.ShowHint($"Достаёшь {itemType}... {timeLeft:0.#} сек.", 1.1f);
                yield return Timing.WaitForSeconds(0.5f);
                timeLeft -= 0.5f;
            }

            if (player.Items.Count < 8 && bag.StoredItems.Count > 0)
            {
                bag.StoredItems.RemoveAt(0);
                player.AddItem(itemType);
                player.ShowHint($"Ты достал {itemType}.", 3f);
            }

            bag.IsBusy = false;
        }

        private BagSession GetOrCreateBag(Player player)
        {
            if (!_bags.TryGetValue(player, out BagSession bag))
            {
                bag = new BagSession(MaxSlots);
                _bags[player] = bag;
            }
            return bag;
        }

        private void CleanupPlayerBag(Player player)
        {
            if (player != null && _bags.TryGetValue(player, out BagSession bag))
            {
                Timing.KillCoroutines(bag.RetrieveCoroutine);
                _bags.Remove(player);
            }
        }

        private void OnDied(DiedEventArgs ev) => CleanupPlayerBag(ev.Player);
        private void OnLeft(LeftEventArgs ev) => CleanupPlayerBag(ev.Player);
        private void OnChangingRole(ChangingRoleEventArgs ev) => CleanupPlayerBag(ev.Player);
    }

    public class BagSession
    {
        public List<ItemType> StoredItems { get; } = new List<ItemType>();
        public bool IsBusy { get; set; }
        public bool WaitingForStoreSelection { get; set; }
        public CoroutineHandle RetrieveCoroutine { get; set; }
        public int MaxSlots { get; }

        public BagSession(int maxSlots) => MaxSlots = maxSlots;
    }
}