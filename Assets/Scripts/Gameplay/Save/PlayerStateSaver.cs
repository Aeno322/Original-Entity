using Bodycam.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Gameplay
{
/// <summary>Saves and restores the player's transform without using scene references.</summary>
[DisallowMultipleComponent]
public sealed class PlayerStateSaver : MonoBehaviour, ISaveable
{
    [SerializeField] private PlayerContext player;
    private UniqueId _uniqueId;

    public string SaveId => _uniqueId != null ? "playerstate:" + _uniqueId.Id : "playerstate";

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (player == null)
            player = GetComponent<PlayerContext>();
    }

    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    public string CaptureState()
    {
        return JsonUtility.ToJson(new State
        {
            px = transform.position.x, py = transform.position.y, pz = transform.position.z,
            ry = transform.eulerAngles.y
        });
    }

    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        if (player != null && player.Hiding != null && player.Hiding.IsHidden)
            player.Hiding.Exit();
        if (player != null)
            player.Teleport(new Vector3(state.px, state.py, state.pz), Quaternion.Euler(0f, state.ry, 0f));
        else
            transform.SetPositionAndRotation(new Vector3(state.px, state.py, state.pz),
                Quaternion.Euler(0f, state.ry, 0f));
    }

    [System.Serializable]
    private sealed class State
    {
        public float px, py, pz;
        public float ry;
    }
}}
