using UnityEngine;
using UnityEngine.UI;

public class ToggleSpineAnim : MonoBehaviour
{
    [Header("Toggle组件")]
    public Toggle toggle;
    [Header("Animator控制器（挂SkeletonMecanim那个物体）")]
    public Animator animator;
    [Header("Animator里Bool参数名，保持一致")]
    public string paramName = "IsOn";

    void OnEnable()
    {
        toggle.onValueChanged.AddListener(OnToggleUpdate);
        // 初始化，打开时同步一次状态
        OnToggleUpdate(toggle.isOn);
    }

    void OnToggleUpdate(bool isOn)
    {
        animator.SetBool(paramName, isOn);
    }

    void OnDisable()
    {
        toggle.onValueChanged.RemoveListener(OnToggleUpdate);
    }
}