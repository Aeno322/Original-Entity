using UnityEngine;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Hinged interactive door controlled by the player with the 'F' key.
    /// Expects this component on the door pivot GameObject whose local Y axis is the hinge.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractableDoor : MonoBehaviour
    {
        [Header("Door State")]
        [SerializeField] private bool isLocked;
        [SerializeField] private bool isOpen;
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float swingDirection = 1f;
        [SerializeField] private float swingSpeed = 4.5f;
        [SerializeField] private float initialAngle;

        [Header("Audio (Optional)")]
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip lockedClip;

        private Quaternion _closedRotation;
        private float _currentAngle;
        private float _targetAngle;
        private float _rattleTimer;
        private AudioSource _audio;

        public bool IsLocked => isLocked;
        public bool IsOpen => isOpen;

        public string GetPromptText()
        {
            if (isLocked) return "[F] Bloqueada";
            return isOpen ? "[F] Cerrar" : "[F] Abrir";
        }

        public void Configure(bool locked, float startAngle, float direction)
        {
            isLocked = locked;
            swingDirection = direction >= 0f ? 1f : -1f;
            initialAngle = startAngle;
            isOpen = Mathf.Abs(startAngle) > 45f;
            _closedRotation = transform.localRotation;
            _currentAngle = startAngle;
            _targetAngle = startAngle;
            transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle, 0f);
        }

        private void Awake()
        {
            // Preserve base closed rotation if configured in editor
            _closedRotation = transform.localRotation * Quaternion.Inverse(Quaternion.Euler(0f, initialAngle, 0f));
            _currentAngle = initialAngle;
            _targetAngle = initialAngle;
            isOpen = Mathf.Abs(initialAngle) > 45f;
            _audio = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (_rattleTimer > 0f)
            {
                _rattleTimer -= Time.deltaTime;
                float shake = Mathf.Sin(_rattleTimer * 55f) * 2.2f * Mathf.Clamp01(_rattleTimer * 4f);
                transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle + shake, 0f);
                return;
            }

            if (Mathf.Abs(_currentAngle - _targetAngle) > 0.05f)
            {
                _currentAngle = Mathf.Lerp(_currentAngle, _targetAngle, 1f - Mathf.Exp(-swingSpeed * Time.deltaTime));
                transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle, 0f);
            }
        }

        public void Interact()
        {
            if (isLocked)
            {
                _rattleTimer = 0.28f;
                PlayClip(lockedClip);
                return;
            }

            isOpen = !isOpen;
            _targetAngle = isOpen ? openAngle * swingDirection : 0f;
            PlayClip(isOpen ? openClip : closeClip);
        }

        public void SetLocked(bool locked)
        {
            isLocked = locked;
        }

        public void Unlock()
        {
            isLocked = false;
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null) return;
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f;
                _audio.maxDistance = 12f;
            }
            _audio.PlayOneShot(clip, 0.75f);
        }
    }
}
