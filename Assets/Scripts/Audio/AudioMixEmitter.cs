using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runtime gains only: the authored Wwise mix and soundbanks stay unchanged.
[DisallowMultipleComponent]
[DefaultExecutionOrder(-20)]
public sealed class AudioMixEmitter : MonoBehaviour
{
    public enum Channel { Voice, Background }

    public const float MaxVolume = 2f;
    public static float VoiceVolume { get; private set; } = 1f;
    public static float BackgroundVolume { get; private set; } = 1f;

    private Channel _channel;
    private AkGameObj _emitter;
    private float _appliedVolume = -1f;
    private bool _usedDefaultListeners;
    private readonly List<AkAudioListener> _listeners = new List<AkAudioListener>();
    private readonly List<AkAudioListener> _appliedListeners = new List<AkAudioListener>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        VoiceVolume = BackgroundVolume = 1f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindSceneEmitters();
    }

    public static float NormalizeVolume(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value)
            ? 1f : Mathf.Clamp(value, 0f, MaxVolume);
    }

    public static void SetVolumes(float voice, float background)
    {
        VoiceVolume = NormalizeVolume(voice);
        BackgroundVolume = NormalizeVolume(background);
    }

    public static void Bind(GameObject source, Channel channel)
    {
        if (!Application.isPlaying || source == null)
            return;

        var mix = source.GetComponent<AudioMixEmitter>();
        if (mix == null)
            mix = source.AddComponent<AudioMixEmitter>();
        mix._channel = channel;
        mix._appliedVolume = -1f;
        mix.ApplyVolume();
    }

    public static void BindSceneEmitters()
    {
        foreach (var controller in FindObjectsByType<MainController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Bind(controller.gameObject, Channel.Background);

        foreach (var ambient in FindObjectsByType<AkAmbient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var eventName = ambient.data?.Name;
            if (eventName != null && (eventName.StartsWith("AMB_", StringComparison.OrdinalIgnoreCase)
                || eventName.StartsWith("MUS_", StringComparison.OrdinalIgnoreCase)
                || eventName.StartsWith("SFX_", StringComparison.OrdinalIgnoreCase)))
                Bind(ambient.gameObject, Channel.Background);
        }

        // Apply this last: interaction effects on an interview share its emitter.
        foreach (var interview in FindObjectsByType<Interview>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Bind(interview.gameObject, Channel.Voice);
    }

    private void OnEnable()
    {
        _appliedVolume = -1f;
        ApplyVolume();
    }

    private void LateUpdate()
    {
        ApplyVolume();
    }

    private void ApplyVolume()
    {
        if (!Application.isPlaying || !AkUnitySoundEngine.IsInitialized())
        {
            _appliedVolume = -1f;
            return;
        }

        if (_emitter == null)
            _emitter = GetComponent<AkGameObj>();
        if (_emitter == null || !_emitter.GameObjIsRegistered())
        {
            _appliedVolume = -1f;
            return;
        }

        _listeners.Clear();
        var usesDefault = _emitter.IsUsingDefaultListeners;
        if (usesDefault)
            AddListeners(AkAudioListener.DefaultListeners.ListenerList);
        AddListeners(_emitter.ListenerList);

        var listenersChanged = usesDefault != _usedDefaultListeners
            || _listeners.Count != _appliedListeners.Count;
        for (int i = 0; !listenersChanged && i < _listeners.Count; i++)
            listenersChanged = _listeners[i] != _appliedListeners[i];

        var volume = _channel == Channel.Voice ? VoiceVolume : BackgroundVolume;
        if (volume == _appliedVolume && !listenersChanged)
            return;

        // Setting a gain freezes Wwise's default listener associations. Rebuild
        // them when cameras/listeners change, preserving explicit associations.
        if (usesDefault)
        {
            AkUnitySoundEngine.ResetListenersToDefault(gameObject);
            foreach (var listener in _emitter.ListenerList)
            {
                if (listener != null && listener.isActiveAndEnabled)
                    AkUnitySoundEngine.AddListener(gameObject, listener.gameObject);
            }
        }

        var result = AkUnitySoundEngine.SetGameObjectOutputBusVolume(
            AkUnitySoundEngine.GetAkGameObjectID(gameObject),
            AkUnitySoundEngine.AK_INVALID_GAME_OBJECT, volume);
        if (result != AKRESULT.AK_Success)
            return;

        _appliedVolume = volume;
        _usedDefaultListeners = usesDefault;
        _appliedListeners.Clear();
        _appliedListeners.AddRange(_listeners);
    }

    private void AddListeners(List<AkAudioListener> listeners)
    {
        foreach (var listener in listeners)
        {
            if (listener != null && listener.isActiveAndEnabled && !_listeners.Contains(listener))
                _listeners.Add(listener);
        }
    }
}
