using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Maps gameplay events to configurable audio clips.</summary>
[DisallowMultipleComponent]
public sealed class AudioEventRelay : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AudioClip itemPickup;
    [SerializeField] private AudioClip itemDrop;
    [SerializeField] private AudioClip doorOpen;
    [SerializeField] private AudioClip doorClose;
    [SerializeField] private AudioClip accessDenied;
    [SerializeField] private AudioClip sensor;
    [SerializeField] private AudioClip alarm;
    [SerializeField] private AudioClip objectiveCompleted;

    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    public void Configure(AudioClip pickup, AudioClip drop, AudioClip open, AudioClip close,
        AudioClip denied, AudioClip sensorClip, AudioClip alarmClip, AudioClip objectiveClip)
    {
        itemPickup = pickup;
        itemDrop = drop;
        doorOpen = open;
        doorClose = close;
        accessDenied = denied;
        sensor = sensorClip;
        alarm = alarmClip;
        objectiveCompleted = objectiveClip;
    }

    private void OnEnable()
    {
        GameplayEvents.ItemPickedUp += OnItemPickedUp;
        GameplayEvents.ItemDropped += OnItemDropped;
        GameplayEvents.DoorStateChanged += OnDoor;
        GameplayEvents.AccessDenied += OnAccessDenied;
        GameplayEvents.SensorTriggered += OnSensor;
        GameplayEvents.AlarmStateChanged += OnAlarm;
        GameplayEvents.ObjectiveStateChanged += OnObjective;
    }

    private void OnDisable()
    {
        GameplayEvents.ItemPickedUp -= OnItemPickedUp;
        GameplayEvents.ItemDropped -= OnItemDropped;
        GameplayEvents.DoorStateChanged -= OnDoor;
        GameplayEvents.AccessDenied -= OnAccessDenied;
        GameplayEvents.SensorTriggered -= OnSensor;
        GameplayEvents.AlarmStateChanged -= OnAlarm;
        GameplayEvents.ObjectiveStateChanged -= OnObjective;
    }

    private void OnItemPickedUp(ItemEvent evt) => Play(itemPickup, evt.WorldObject);
    private void OnItemDropped(ItemEvent evt) => Play(itemDrop, evt.WorldObject);
    private void OnDoor(DoorEvent evt) => Play(evt.IsOpen ? doorOpen : doorClose, null);
    private void OnAccessDenied(string id, string reason) => Play(accessDenied, null);
    private void OnSensor(string id) => Play(sensor, null);
    private void OnAlarm(bool active) { if (active) Play(alarm, null); }
    private void OnObjective(string id, ObjectiveState state) { if (state == ObjectiveState.Completed) Play(objectiveCompleted, null); }

    private void Play(AudioClip clip, GameObject at)
    {
        if (clip == null)
            return;
        if (AudioManager.Instance == null)
            return;
        if (at != null)
            AudioManager.Instance.PlayAt(clip, at.transform.position, volume);
        else
            AudioManager.Instance.PlayAt(clip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, volume, 40f, 128, false);
    }
}}
