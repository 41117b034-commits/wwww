using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(AudioSource))]
public class UIButtonSound : MonoBehaviour
{
    public AudioClip clickSound;

    private static UIButtonSound instance;
    private AudioSource audioSource;
    private double lastClickTime = double.NegativeInfinity;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            if (instance.clickSound == null && clickSound != null)
            {
                instance.clickSound = clickSound;
            }

            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = true;

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        StartCoroutine(BindButtonsAfterSceneLoad());
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            instance = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(BindButtonsAfterSceneLoad());
    }

    private IEnumerator BindButtonsAfterSceneLoad()
    {
        // Let duplicate scene-local UIAudio objects destroy themselves first.
        yield return null;

        Button[] buttons = FindObjectsByType<Button>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < buttons.Length; i++)
        {
            BindButton(buttons[i]);
        }
    }

    public static void RegisterButton(Button button)
    {
        if (instance != null)
        {
            instance.BindButton(button);
        }
    }

    private void BindButton(Button button)
    {
        if (button == null)
        {
            return;
        }

        // Some menu cards serialize this callback, others are bound at runtime.
        // A scene-local UIAudio can also be replaced by the persistent instance.
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); ++i)
        {
            if (button.onClick.GetPersistentTarget(i) is UIButtonSound &&
                button.onClick.GetPersistentMethodName(i) == nameof(PlayClickSound))
                button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
        }
        button.onClick.RemoveListener(PlayClickSound);
        button.onClick.AddListener(PlayClickSound);
    }

    public void PlayClickSound()
    {
        var output = instance;
        if (!output || !output.clickSound || !output.audioSource) return;
        double now = Time.realtimeSinceStartupAsDouble;
        // Coalesce duplicate submits from the same release, including adjacent input updates.
        if (now - output.lastClickTime < .055) return;
        output.lastClickTime = now;
        output.audioSource.clip = output.clickSound;
        output.audioSource.Play();
    }
}
