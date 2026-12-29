using UnityEngine;

namespace Cafard
{
    public enum FocusKind { None, Item, Sell, Leave, Interactable, Downed, Vehicle, LeaveHideout }

    /// <summary>Ce que la touche « Prendre » fera maintenant.</summary>
    public struct Focus
    {
        public FocusKind kind;
        public Transform anchor;
        public ItemPickUp item;
        public MapInteractable interactable;
        public RoachController1 roach;
        public CarControl car;
        public bool blocked;
    }

    public static class InteractionFinder
    {
        const float InteractRange = 1.7f;

        /// <summary>Priorité : copain à terre, vente, objet, élément de la carte, voiture.</summary>
        public static Focus Find(RoachController1 me, Collider[] cache, LayerMask items, float pickupRange, float carRange, LayerMask cars)
        {
            Vector3 origin = me.transform.position;

            foreach (RoachController1 mate in RoachController1.All)
                if (mate != null && mate != me && mate.Stance == Stance.Downed &&
                    Vector3.Distance(origin, mate.transform.position) < InteractRange)
                    return new Focus { kind = FocusKind.Downed, roach = mate, anchor = mate.transform };

            GlobalEconomyManager director = GlobalEconomyManager._instance;
            ShopZone shop = ShopZone.Instance;
            bool atShop = shop != null && director != null && director.NightRunning && shop.IsNear(origin);
            if (atShop && me.IsCarrying)
                return new Focus { kind = FocusKind.Sell, anchor = shop.transform };

            ItemPickUp item = BestItem(me, origin, cache, items, pickupRange);
            if (item != null)
                return new Focus { kind = FocusKind.Item, item = item, anchor = item.transform, blocked = me.Carried.Count >= me.CarrySlots };

            if (MapContent.Instance != null)
            {
                MapInteractable closest = null;
                float best = InteractRange;
                foreach (MapInteractable candidate in MapContent.Instance.Interactables)
                {
                    float distance = Vector3.Distance(origin, candidate.UsePoint);
                    if (distance >= best) continue;
                    best = distance;
                    closest = candidate;
                }
                if (closest != null)
                    return new Focus
                    {
                        kind = FocusKind.Interactable, interactable = closest, anchor = closest.transform,
                        blocked = !closest.Ready || (closest.type == InteractableType.Vent && me.IsCarrying && me.Carried[0].weight >= 5f)
                    };
            }

            if (atShop && director.QuotaReached && !director.Leaving)
                return new Focus { kind = FocusKind.Leave, anchor = shop.transform };

            int count = Physics.OverlapSphereNonAlloc(origin, carRange, cache, cars, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                CarControl car = cache[i].GetComponentInParent<CarControl>();
                if (car != null && car.GetFreeSeat() >= 0) return new Focus { kind = FocusKind.Vehicle, car = car, anchor = car.transform };
            }
            return default;
        }

        static ItemPickUp BestItem(RoachController1 me, Vector3 origin, Collider[] cache, LayerMask mask, float range)
        {
            ItemPickUp best = null;
            float bestScore = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(origin, range * 1.35f, cache, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                ItemPickUp item = cache[i].GetComponentInParent<ItemPickUp>();
                if (item == null || item.Holder != null || item.Sold) continue;
                Vector3 to = item.transform.position - origin;
                // Proche et devant soi d'abord.
                float score = to.magnitude * (1.6f - 0.6f * Vector3.Dot(to.normalized, me.transform.forward));
                if (score >= bestScore) continue;
                bestScore = score;
                best = item;
            }
            return best;
        }
    }
}
