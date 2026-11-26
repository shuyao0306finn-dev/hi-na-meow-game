using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.PauseMenu
{
    public sealed class PauseMenuPage:MonoBehaviour
    {
        public BasicButtonInteraction back,resume,restart,exit;
        public Button blankArea;
        public bool blankAreaReturns=true;
        public UnityEvent onResumeRequested=new UnityEvent();
        public UnityEvent onRestartRequested=new UnityEvent();
        public UnityEvent onExitRequested=new UnityEvent();
        public bool IsOpen {get;private set;}
        public bool AwaitingHost {get;private set;}
        void Awake()
        {
            back.onActivated.AddListener(Resume);resume.onActivated.AddListener(Resume);
            restart.onActivated.AddListener(Restart);exit.onActivated.AddListener(Exit);
            blankArea.onClick.AddListener(()=>{if(blankAreaReturns)Resume();});
        }
        public void Open(){gameObject.SetActive(true);IsOpen=true;AwaitingHost=false;SetInteractable(true);}
        public void Close()
        {
            IsOpen=false;AwaitingHost=false;CancelMotion();gameObject.SetActive(false);
        }
        void SetInteractable(bool value)
        {
            foreach(var motion in new[]{back,resume,restart,exit})motion.GetComponent<Button>().interactable=value;
            blankArea.interactable=value;
        }
        void CancelMotion(){foreach(var motion in new[]{back,resume,restart,exit})if(motion)motion.CancelPending();}
        void Request(UnityEvent action)
        {
            if(!IsOpen||AwaitingHost)return;
            AwaitingHost=true;CancelMotion();SetInteractable(false);
            action.Invoke();
        }
        public void Resume(){Request(onResumeRequested);}
        public void Restart(){Request(onRestartRequested);}
        public void Exit(){Request(onExitRequested);}
        // Confirmation cancelled, or the host operation failed: retain the paused page.
        public void ReleaseRequest(){if(!IsOpen)return;AwaitingHost=false;SetInteractable(true);}
        void OnDisable(){IsOpen=false;AwaitingHost=false;CancelMotion();}
    }
}
