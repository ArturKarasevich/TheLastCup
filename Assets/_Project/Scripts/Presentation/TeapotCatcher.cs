using TheLastCup.Core;
using TheLastCup.Data;
using UnityEngine;

namespace TheLastCup.Presentation
{
    [RequireComponent(typeof(Collider))]
    public class TeapotCatcher : MonoBehaviour
    {
        private HerbInfo _lastCaughtHerb;
        private Teapot _teapot;

        private void Awake()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
            _teapot = GetComponentInParent<Teapot>();
        }

        private void OnTriggerEnter(Collider other)
        {
            var leaf = other.GetComponentInParent<FallingLeaf>();
            if (leaf != null && leaf.HerbData != null)
            {
                if (_teapot == null)
                    _teapot = GetComponentInParent<Teapot>();

                int slotIdx = (int)leaf.HerbData.SlotType;
                if (_teapot == null ||
                    _teapot.State != TeapotState.CollectingHerbs ||
                    _teapot.Slots == null ||
                    slotIdx < 0 || slotIdx >= _teapot.Slots.Length ||
                    _teapot.Slots[slotIdx] != null)
                {
                    return;
                }

                leaf.MarkCaught(transform);

                if (_lastCaughtHerb != leaf.HerbData)
                {
                    _lastCaughtHerb = leaf.HerbData;
                    GameEvents.RequestAddHerb(leaf.HerbData);
                    CancelInvoke(nameof(ResetCatch));
                    Invoke(nameof(ResetCatch), 0.6f);
                }
            }
        }

        private void ResetCatch()
        {
            _lastCaughtHerb = null;
        }
    }
}
