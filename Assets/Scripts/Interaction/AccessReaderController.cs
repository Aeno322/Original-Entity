using System.Collections;
using System.Collections.Generic;
using Bodycam.Gameplay;
using UnityEngine;

namespace OriginalEntity.Interaction
{
    /// <summary>Electronic credential reader attached to an existing reader prop.</summary>
    [DisallowMultipleComponent]
    public sealed class AccessReaderController : MonoBehaviour, IInteractable
    {
        [SerializeField] private string displayName = "Lector de acceso";
        [SerializeField, Range(0, 5)] private int requiredAuthorizationLevel = 1;
        [SerializeField] private string requiredCardItemId;
        [SerializeField] private string additionalRequiredItemId;
        [SerializeField] private InteractableDoor targetDoor;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Light indicatorLight;
        [SerializeField] private AudioClip feedbackClip;
        [SerializeField] private AudioClip deniedClip;
        [SerializeField] private AudioClip processingClip;
        [SerializeField] private AudioSource audioSource;
        [SerializeField, Min(0.05f)] private float feedbackDuration = 0.45f;
        [Header("Use Requirements")]
        [SerializeField, Min(0.2f)] private float maxUseDistance = 1.25f;
        [SerializeField, Min(0.05f)] private float aimRadius = 0.4f;

        private readonly List<InteractionAction> _actions = new List<InteractionAction>(1);
        private MaterialPropertyBlock _properties;
        private Coroutine _feedback;
        private bool _processing;
        private const float ProcessingDuration = 0.18f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public string DisplayName => displayName;
        public bool IsProcessing => _processing;
        public string RequiredCardItemId => requiredCardItemId;
        public InteractableDoor TargetDoor => targetDoor;
        public float MaxUseDistance => maxUseDistance;
        public float AimRadius => aimRadius;

        public void Configure(string label, int requiredLevel, InteractableDoor door,
            string additionalItemId = null, AudioClip authorizedBeep = null, AudioClip rejectedBeep = null)
        {
            displayName = string.IsNullOrWhiteSpace(label) ? "Lector de acceso" : label;
            requiredAuthorizationLevel = Mathf.Clamp(requiredLevel, 0, 5);
            targetDoor = door;
            additionalRequiredItemId = additionalItemId ?? string.Empty;
            if (authorizedBeep != null)
                feedbackClip = authorizedBeep;
            if (rejectedBeep != null)
                deniedClip = rejectedBeep;
            EnsureAudio();
            EnsureIndicator();
            SetIndicator(Color.yellow);
            ResetIndicatorImmediate();
        }

        public void ConfigureCardId(string cardItemId) => requiredCardItemId = cardItemId ?? string.Empty;

        public void ConfigureUseRange(float distance, float radius)
        {
            maxUseDistance = Mathf.Max(0.2f, distance);
            aimRadius = Mathf.Max(0.05f, radius);
        }

        public void SetTargetDoor(InteractableDoor door) => targetDoor = door;

        public void ConfigureAudio(AudioClip authorizedBeep, AudioClip rejectedBeep, AudioClip processing)
        {
            feedbackClip = authorizedBeep;
            deniedClip = rejectedBeep;
            processingClip = processing;
            EnsureAudio();
        }

        public bool CanInteract(InteractionContext context) => targetDoor != null;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            _actions.Clear();
            bool closeEnough = IsCloseEnough(context);
            bool aimed = IsAimedAt(context);
            string reason = !closeEnough ? "Acércate al lector"
                : (!aimed ? "Apunta al lector" : null);

            _actions.Add(new InteractionAction(InteractionType.Activate,
                _processing ? "Procesando..." : "Usar lector", "E",
                !_processing && closeEnough && aimed,
                _processing ? "Lector procesando" : reason));
            return _actions;
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            Inventory inventory = context?.Inventory;
            if (_processing)
                return false;
            if (targetDoor == null || inventory == null)
            {
                Reject("Lector fuera de servicio");
                return false;
            }

            if (!IsCloseEnough(context))
            {
                Reject("Acércate al lector");
                return false;
            }

            if (!IsAimedAt(context))
            {
                Reject("Apunta al lector");
                return false;
            }

            _processing = true;
            SetIndicator(Color.yellow);
            PlayClip(processingClip, 0.4f);
            StartCoroutine(ProcessCredential(inventory));
            return true;
        }

        private bool IsCloseEnough(InteractionContext context)
        {
            if (context == null)
                return false;

            Vector3 eye = context.Camera != null
                ? context.Camera.transform.position
                : (context.Actor != null ? context.Actor.transform.position : context.RayOrigin);
            return Vector3.Distance(eye, transform.position) <= maxUseDistance;
        }

        private bool IsAimedAt(InteractionContext context)
        {
            if (context == null)
                return false;

            Vector3 toReader = transform.position - context.RayOrigin;
            float forward = Vector3.Dot(toReader, context.RayDirection);
            if (forward <= 0f)
                return false;

            Vector3 closest = context.RayOrigin + context.RayDirection * forward;
            return Vector3.Distance(closest, transform.position) <= aimRadius;
        }

        private IEnumerator ProcessCredential(Inventory inventory)
        {
            yield return new WaitForSeconds(ProcessingDuration);

            bool hasCard = false;
            List<ItemInstance> cards = inventory.FindAll(ItemCategory.Card);
            for (int i = 0; i < cards.Count; i++)
            {
                ItemDefinition definition = cards[i].Definition;
                if (definition == null)
                    continue;
                if (definition.AuthorizationLevel < requiredAuthorizationLevel)
                    continue;
                if (!string.IsNullOrWhiteSpace(requiredCardItemId) &&
                    !string.Equals(definition.ItemId, requiredCardItemId, System.StringComparison.Ordinal))
                    continue;
                hasCard = true;
                break;
            }

            if (!hasCard || (!string.IsNullOrWhiteSpace(additionalRequiredItemId) &&
                             !inventory.Has(additionalRequiredItemId)))
            {
                Reject(!hasCard ? "Tarjeta sin autorización suficiente" : "Se requiere otra credencial");
                _processing = false;
                yield break;
            }

            SetIndicator(Color.green);
            PlayFeedback(true);
            if (_feedback != null)
                StopCoroutine(_feedback);
            _feedback = StartCoroutine(ResetIndicator());
            targetDoor.Unlock();
            GameplayEvents.Message("Acceso autorizado: " + targetDoor.DisplayName);
            targetDoor.Interact();
            _processing = false;
        }

        private void Reject(string message)
        {
            SetIndicator(Color.red);
            PlayFeedback(false);
            if (_feedback != null)
                StopCoroutine(_feedback);
            _feedback = StartCoroutine(ResetIndicator());
            GameplayEvents.Message(message);
            GameplayEvents.RaiseAccessDenied(name, message);
        }

        private IEnumerator ResetIndicator()
        {
            yield return new WaitForSeconds(feedbackDuration);
            SetIndicator(Color.yellow);
            _feedback = null;
        }

        private void ResetIndicatorImmediate()
        {
            if (_feedback != null)
            {
                StopCoroutine(_feedback);
                _feedback = null;
            }
            SetIndicator(Color.yellow);
        }

        private void SetIndicator(Color color)
        {
            if (indicator != null)
            {
                _properties ??= new MaterialPropertyBlock();
                indicator.GetPropertyBlock(_properties);
                _properties.SetColor(BaseColorId, color);
                _properties.SetColor(ColorId, color);
                indicator.SetPropertyBlock(_properties);
            }

            if (indicatorLight != null)
                indicatorLight.color = color;
        }

        private void EnsureAudio()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 1f;
                audioSource.maxDistance = 8f;
                audioSource.playOnAwake = false;
            }
        }

        /// <summary>
        /// Creates a small colored LED plus a tiny point light so the reader state is
        /// visible even when the source prop has a single multi-material renderer.
        /// </summary>
        private void EnsureIndicator()
        {
            if (indicator == null)
            {
                Transform existing = transform.Find("ReaderIndicator");
                if (existing != null)
                {
                    indicator = existing.GetComponent<Renderer>();
                    indicatorLight = existing.GetComponentInChildren<Light>();
                }
            }

            if (indicator == null)
            {
                GameObject led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                led.name = "ReaderIndicator";
                led.transform.SetParent(transform, false);
                led.transform.localPosition = new Vector3(0f, 0.13f, 0.07f);
                led.transform.localScale = Vector3.one * 0.035f;
                Collider collider = led.GetComponent<Collider>();
                if (collider != null)
                    Destroy(collider);
                indicator = led.GetComponent<Renderer>();

                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    Material material = new Material(shader) { name = "ReaderIndicatorRuntime" };
                    if (material.HasProperty(BaseColorId))
                        material.SetColor(BaseColorId, Color.yellow);
                    if (material.HasProperty(ColorId))
                        material.SetColor(ColorId, Color.yellow);
                    indicator.sharedMaterial = material;
                }

                GameObject lightObject = new GameObject("IndicatorLight");
                lightObject.transform.SetParent(led.transform, false);
                indicatorLight = lightObject.AddComponent<Light>();
                indicatorLight.type = LightType.Point;
                indicatorLight.range = 0.6f;
                indicatorLight.intensity = 0.5f;
                indicatorLight.shadows = LightShadows.None;
            }
        }

        private void PlayFeedback(bool authorized)
        {
            AudioClip clip = authorized ? feedbackClip : deniedClip;
            if (audioSource == null || clip == null)
                return;
            audioSource.pitch = authorized ? 1f : 0.72f;
            audioSource.PlayOneShot(clip, 0.65f);
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, volume);
        }
    }
}
