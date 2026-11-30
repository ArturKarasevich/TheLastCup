using System;
using System.Collections;
using System.Collections.Generic;
using TheLastCup.Core;
using TheLastCup.Data;
using UnityEngine;

namespace TheLastCup.Presentation
{
    public class GuestCharacter : MonoBehaviour
    {
        [System.Serializable]
        public struct GuestModelItem
        {
            public string spiritId;
            public GameObject modelRoot;
            public GuestAnimator guestAnimator;
        }

        [Header("Models")]
        [SerializeField] private GuestModelItem[] _guestModels;

        [Header("Camera")]
        [SerializeField] private Transform _lookPoint;

        [Header("Animator Phase Durations (Fallback)")]
        [SerializeField] private float _enterAnimDuration = 1.5f;
        [SerializeField] private float _tableAnimDuration = 1.2f;
        [SerializeField] private float _exitAnimDuration = 1.5f;

        private readonly HashSet<string> _stayingGuestIds = new HashSet<string>();
        private GuestInfo _pendingGuest;
        private GuestModelItem _currentModelEntry;
        private GameObject _currentModel;
        private GuestAnimator _currentAnimator;
        private Coroutine _animWaitCoroutine;
        private bool _animEventCompleted;

        private bool _isSitting;
        private bool _isGoingToTable;
        private bool _isLeaving;
        private bool _waitFadeToReturn;
        private bool _waitFadeToHide;
        private string _pendingTableSpiritId;
        private GameObject _pendingTableModel;

        private void OnEnable()
        {
            GameEvents.OnGuestArrived += OnGuestArrived;
            GameEvents.OnGuestDoorOpened += OnDoorOpened;
            GameEvents.OnTeaChecked += OnTeaChecked;
            GameEvents.OnGuestResultReached += OnGuestResultReached;
            GameEvents.OnGuestDone += OnGuestFinished;
            GameEvents.OnSnapCameraBackRequested += OnCameraReturnedToCounter;
            GameEvents.OnSnapCameraRequested += OnCameraSnappedForEnding;
            GameEvents.OnGuestExitDoorOpened += OnExitDoorOpened;
            GameEvents.OnDebugSnapGuest += OnDebugSnapGuest;
        }

        private void OnDisable()
        {
            GameEvents.OnGuestArrived -= OnGuestArrived;
            GameEvents.OnGuestDoorOpened -= OnDoorOpened;
            GameEvents.OnTeaChecked -= OnTeaChecked;
            GameEvents.OnGuestResultReached -= OnGuestResultReached;
            GameEvents.OnGuestDone -= OnGuestFinished;
            GameEvents.OnSnapCameraBackRequested -= OnCameraReturnedToCounter;
            GameEvents.OnSnapCameraRequested -= OnCameraSnappedForEnding;
            GameEvents.OnGuestExitDoorOpened -= OnExitDoorOpened;
            GameEvents.OnDebugSnapGuest -= OnDebugSnapGuest;
        }

        private void Awake()
        {
            MakeGuestModelsUnique();
            HideTempModels();
        }

        private void MakeGuestModelsUnique()
        {
            if (_guestModels == null) return;

            var usedRoots = new HashSet<GameObject>();
            for (int i = 0; i < _guestModels.Length; i++)
            {
                GameObject root = _guestModels[i].modelRoot;
                if (!root) continue;

                if (!usedRoots.Add(root))
                {
                    var clone = Instantiate(root, root.transform.parent);
                    clone.name = $"{root.name}_{_guestModels[i].spiritId}";
                    clone.SetActive(false);
                    _guestModels[i].modelRoot = clone;
                    if (_guestModels[i].guestAnimator && _guestModels[i].guestAnimator.gameObject == root)
                        _guestModels[i].guestAnimator = clone.GetComponent<GuestAnimator>();
                }
            }
        }

        private void OnGuestResultReached(string spiritId, TalkOutcomeData outcome)
        {
            if (outcome == null) return;

            if (outcome.staysInside)
                _stayingGuestIds.Add(spiritId);
        }

        private void OnGuestArrived(GuestInfo spirit)
        {
            _isSitting = false;
            _isGoingToTable = false;
            _isLeaving = false;
            _waitFadeToReturn = false;
            _waitFadeToHide = false;

            HideTempModels();
            _pendingGuest = spirit;
        }

        private void OnDoorOpened()
        {
            if (_pendingGuest == null || _guestModels == null) return;

            _currentModel = null;
            GuestModelItem? fallbackEntry = null;
            foreach (var entry in _guestModels)
            {
                if (!entry.modelRoot) continue;
                if (fallbackEntry == null)
                    fallbackEntry = entry;

                if (entry.spiritId == _pendingGuest.id)
                {
                    _currentModelEntry = entry;
                    _currentModel = entry.modelRoot;
                    break;
                }
            }

            if (!_currentModel && fallbackEntry.HasValue)
            {
                _currentModelEntry = fallbackEntry.Value;
                _currentModel = _currentModelEntry.modelRoot;
            }

            if (!_currentModel)
            {
                GameEvents.SendGuestAtCounter(_pendingGuest);
                return;
            }

            _currentModel.SetActive(true);
            _currentAnimator = _currentModelEntry.guestAnimator;
            if (_currentAnimator != null)
                _currentAnimator.FindAnimator();
            else
                _currentAnimator = FindAnimator(_currentModel);
            if (_currentAnimator != null)
            {
                _currentAnimator.ResetAnimator();
                _currentAnimator.PlayEnterAnimation();
            }

            StartAnimatorPhase(_enterAnimDuration, OnArrivedAtCounter);
        }

        private void OnArrivedAtCounter()
        {
            bool isTwist = _pendingGuest != null && _pendingGuest.isTwistGuest;
            if (_currentAnimator != null)
            {
                _currentAnimator.SetWalking(false);
                if (isTwist)
                    _currentAnimator.SetCollapsed(true);
                else
                    _currentAnimator.SetSitting(true);
            }

            LookAtGuest();
            GameEvents.SendGuestAtCounter(_pendingGuest);
        }

        private void OnTeaChecked(Domain.TeaResult result, GuestInfo spirit)
        {
            if (result != null && _currentAnimator != null)
                _currentAnimator.PlayTeaReaction(result.MatchCount);

            if (spirit != null && spirit.isTwistGuest)
            {
                LookAtGuest();
                return;
            }

            if (result != null && result.MatchCount >= 2 && _currentModel)
            {
                _isSitting = true;
                _isGoingToTable = true;
                if (_currentAnimator != null)
                    _currentAnimator.PlayGoToTableAnimation();

                _pendingTableSpiritId = spirit.id;
                _pendingTableModel = _currentModel;
                StartAnimatorPhase(_tableAnimDuration, OnArrivedAtTable);
                return;
            }

            LookAtGuest();
        }

        private void OnArrivedAtTable()
        {
            _isGoingToTable = false;

            if (_currentAnimator != null)
            {
                _currentAnimator.SetWalking(false);
                _currentAnimator.SetSitting(true);
            }

            GameEvents.SendGuestSatAtTable(_pendingTableSpiritId, _pendingTableModel);
        }

        private void OnGuestFinished()
        {
            if (_isSitting)
            {
                _waitFadeToReturn = true;
                return;
            }

            StartGuestExit();
        }

        private void OnCameraReturnedToCounter()
        {
            if (!_waitFadeToReturn) return;
            _waitFadeToReturn = false;

            StartGuestExit();
        }

        private void OnCameraSnappedForEnding(Transform _)
        {
            if (!_waitFadeToHide) return;
            _waitFadeToHide = false;

            _isSitting = false;
            HideTempModels();
            _pendingGuest = null;
        }

        private void StartGuestExit()
        {
            if (_pendingGuest != null && _pendingGuest.isTwistGuest)
            {
                _waitFadeToHide = true;
                GameEvents.SendGuestLeft();
                return;
            }

            if (_pendingGuest != null && _stayingGuestIds.Contains(_pendingGuest.id))
            {
                _stayingGuestIds.Add(_pendingGuest.id);
                _isSitting = false;
                _currentModel = null;
                GameEvents.SendGuestLeft();
                return;
            }

            _isLeaving = true;
            GameEvents.RequestGuestExitDoor();
        }

        private void OnExitDoorOpened()
        {
            if (!_isLeaving) return;

            if (_currentModel)
            {
                if (_currentAnimator != null)
                    _currentAnimator.PlayLeaveAnimation();

                StartAnimatorPhase(_exitAnimDuration, FinishExit);
            }
            else
            {
                FinishExit();
            }
        }

        // Can be called from Animation Events on spirit clips to finish the active phase immediately.
        public void NotifyAnimationPhaseCompleted()
        {
            _animEventCompleted = true;
        }

        private void StartAnimatorPhase(float fallbackDuration, Action onComplete)
        {
            if (_animWaitCoroutine != null)
                StopCoroutine(_animWaitCoroutine);

            _animEventCompleted = false;

            if (_currentAnimator == null || !_currentAnimator.HasActiveController)
            {
                onComplete?.Invoke();
                return;
            }

            _animWaitCoroutine = StartCoroutine(WaitForAnimatorPhaseRoutine(fallbackDuration, onComplete));
        }

        private IEnumerator WaitForAnimatorPhaseRoutine(float fallbackDuration, Action onComplete)
        {
            float elapsed = 0f;
            float maxWait = Mathf.Max(0.1f, fallbackDuration);

            // Give Animator one frame to enter the new state/transition.
            yield return null;

            while (!_animEventCompleted && elapsed < maxWait)
            {
                if (_currentAnimator == null || !_currentAnimator.HasActiveController)
                    break;

                if (_currentAnimator.IsCurrentNonLoopingStateFinished())
                    break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            _animWaitCoroutine = null;
            onComplete?.Invoke();
        }

        private static GuestAnimator FindAnimator(GameObject model)
        {
            if (!model) return null;

            GuestAnimator anim = model.GetComponent<GuestAnimator>();
            if (anim == null)
                anim = model.AddComponent<GuestAnimator>();
            else
                anim.FindAnimator();

            return anim;
        }

        private void FinishExit()
        {
            _isLeaving = false;
            _isSitting = false;
            HideTempModels();
            GameEvents.SendGuestLeft();
        }

        private void OnDebugSnapGuest()
        {
            if (!_currentModel) return;

            if (_animWaitCoroutine != null)
            {
                StopCoroutine(_animWaitCoroutine);
                _animWaitCoroutine = null;
            }

            if (_isLeaving)
                FinishExit();
            else if (_isGoingToTable)
                OnArrivedAtTable();
            else if (_pendingGuest != null)
                OnArrivedAtCounter();
        }

        private void LookAtGuest()
        {
            if (_lookPoint)
                GameEvents.RequestCameraLook(_lookPoint);
        }

        private void HideTempModels()
        {
            if (_animWaitCoroutine != null)
            {
                StopCoroutine(_animWaitCoroutine);
                _animWaitCoroutine = null;
            }

            _currentModel = null;
            _currentAnimator = null;
            if (_guestModels == null) return;

            foreach (var entry in _guestModels)
            {
                if (entry.modelRoot && !_stayingGuestIds.Contains(entry.spiritId))
                    entry.modelRoot.SetActive(false);
            }
        }
    }
}
