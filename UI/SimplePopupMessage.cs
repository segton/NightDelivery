using System.Collections;
using TMPro;
using UnityEngine;

public class SimplePopupMessage : MonoBehaviour
{
    [SerializeField] private GameObject rootObject;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float displayDuration = 1.5f;

    private Coroutine currentRoutine;

    private void Awake()
    {
        if (rootObject != null)
            rootObject.SetActive(false);
    }

    public void ShowMessage(string message)
    {
        if (currentRoutine != null)
            StopCoroutine(currentRoutine);

        currentRoutine = StartCoroutine(ShowRoutine(message));
    }

    private IEnumerator ShowRoutine(string message)
    {
        if (messageText != null)
            messageText.text = message;

        if (rootObject != null)
            rootObject.SetActive(true);

        yield return new WaitForSeconds(displayDuration);

        if (rootObject != null)
            rootObject.SetActive(false);

        currentRoutine = null;
    }
}