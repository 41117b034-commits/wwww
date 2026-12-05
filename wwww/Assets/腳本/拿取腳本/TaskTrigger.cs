using UnityEngine;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TaskTrigger : MonoBehaviour
{
    [Header("介面")]
    public GameObject taskPanel;
    public TMP_Text taskText;

    [Header("任務設定")]
    public GameObject targetItem;
    public string missionMessage = "請拿起指定物品";
    public string completeMessage = "任務完成！";

    private bool taskStarted;
    private bool taskCompleted;

    XRGrabInteractable targetGrab;

    void OnEnable()
    {
        PickupItem.OnItemPickedUp += CheckPickedItem;
        targetGrab = targetItem ? targetItem.GetComponent<XRGrabInteractable>() : null;
        if (targetGrab) targetGrab.selectEntered.AddListener(OnGrabbed);
    }

    void OnDisable()
    {
        PickupItem.OnItemPickedUp -= CheckPickedItem;
        if (targetGrab) targetGrab.selectEntered.RemoveListener(OnGrabbed);
    }

    void Start()
    {
        if (taskPanel != null)
        {
            taskPanel.SetActive(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || taskCompleted)
        {
            return;
        }

        taskStarted = true;

        if (taskText != null)
        {
            taskText.text = missionMessage;
        }

        if (taskPanel != null)
        {
            taskPanel.SetActive(true);
        }

        Debug.Log("任務開始");
    }

    void OnGrabbed(SelectEnterEventArgs args) => CheckPickedItem(targetItem);

    void CheckPickedItem(GameObject pickedItem)
    {
        if (!taskStarted || taskCompleted)
        {
            return;
        }

        if (pickedItem != targetItem)
        {
            return;
        }

        taskCompleted = true;

        if (taskText != null)
        {
            taskText.text = completeMessage;
        }

        Debug.Log("任務完成：" + pickedItem.name);

        Invoke(nameof(HideTaskPanel), 2f);
    }

    void HideTaskPanel()
    {
        if (taskPanel != null)
        {
            taskPanel.SetActive(false);
        }
    }
}