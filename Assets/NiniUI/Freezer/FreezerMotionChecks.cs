using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.Freezer
{
    // Focused checks for the title artwork and shared hover/click feedback only.
    public sealed class FreezerMotionChecks : MonoBehaviour
    {
        public FreezerPreviewHost host;
        string directory;
        int passed;
        void Check(bool ok,string label)
        {
            if(!ok)
            {
                File.WriteAllText(Path.Combine(directory,"motion-failure.txt"),label);
                Debug.LogError("FREEZER_MOTION_FAIL "+label);
                #if !UNITY_EDITOR
                Application.Quit(1);
                #endif
                throw new Exception(label);
            }
            passed++;Debug.Log("FREEZER_MOTION_PASS "+label);
        }
        PointerEventData Pointer(GameObject go)
        {
            Canvas.ForceUpdateCanvases();
            var rect=(RectTransform)go.transform;
            return new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
        }
        void Click(Button button)
        {
            var ev=Pointer(button.gameObject);var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(ev,hits);
            Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==button,"click reaches "+button.name);
            ExecuteEvents.Execute(button.gameObject,ev,ExecuteEvents.pointerClickHandler);
        }
        IEnumerator Hover(Button button)
        {
            var motion=button.GetComponent<FreezerButtonMotion>();
            var ev=Pointer(button.gameObject);motion.OnPointerEnter(ev);yield return new WaitForSecondsRealtime(.2f);
            Check(button.transform.localScale.x>1.045f&&button.transform.localScale.x<1.08f,"hover grows "+button.name);
            motion.OnPointerExit(ev);yield return new WaitForSecondsRealtime(.25f);
            Check(Mathf.Abs(button.transform.localScale.x-1)<.005f,"exit resets "+button.name);
        }
        public IEnumerator Run(string output)
        {
            directory=output;Directory.CreateDirectory(directory);yield return new WaitForSecondsRealtime(.6f);
            var page=host.page;var module=EventSystem.current.GetComponent<StandaloneInputModule>();
            // Clear live-pointer hover before disabling input so screenshots are reproducible.
            var farPointer=new PointerEventData(EventSystem.current){position=new Vector2(-1000,-1000)};
            foreach(var motion in FindObjectsOfType<FreezerButtonMotion>())motion.OnPointerExit(farPointer);
            page.titleHover.OnPointerExit(farPointer);module.enabled=false;Time.timeScale=0;
            var title=page.titleHover.transform.Find("Title").GetComponent<Image>();
            Check(title.sprite.rect.size==new Vector2(180,82),"title includes complete stroke and padding");
            Check(page.titleHover.GetComponent<Button>()==null,"title has no unintended click action");
            var ev=Pointer(page.titleHover.gameObject);var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(ev,hits);
            Check(hits.Count>0&&hits[0].gameObject==page.titleHover.gameObject,"title hover region receives pointer");
            page.titleHover.OnPointerEnter(ev);yield return new WaitForSecondsRealtime(.22f);
            Check(page.titleHover.transform.localScale.x>1.045f,"title hover grows while paused");
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(directory,"title-hover.png"));yield return new WaitForSecondsRealtime(.15f);
            page.titleHover.OnPointerExit(ev);yield return new WaitForSecondsRealtime(.25f);
            Check(Mathf.Abs(page.titleHover.transform.localScale.x-1)<.005f,"title exit restores original size");

            foreach(var card in page.Cards)
            {
                page.RevealItem(card.ItemId);yield return null;
                yield return Hover(card.takeButton);yield return Hover(card.putButton);
            }
            page.RevealItem("ING-CREAM");yield return null;
            var blocked=page.FindCard("ING-CREAM").takeButton;int requests=host.Requests;
            Check(!blocked.interactable,"blocked button remains unavailable");Click(blocked);
            yield return new WaitForSecondsRealtime(.1f);
            Check(blocked.GetComponent<FreezerButtonMotion>().Playing&&blocked.transform.localScale.x>1,"blocked button bounces");
            yield return new WaitForSecondsRealtime(.22f);
            Check(host.Requests==requests&&page.feedback.text==FreezerPolicy.NeedBowl,"blocked click gives reason without operation");

            page.RevealItem("ING-HAM");yield return null;var take=page.FindCard("ING-HAM").takeButton;requests=host.Requests;
            host.holdResponses=true;Click(take);take.onClick.Invoke();yield return new WaitForSecondsRealtime(.1f);
            Check(take.GetComponent<FreezerButtonMotion>().Playing&&host.Requests==requests,"take waits for bounce before callback");
            yield return new WaitForSecondsRealtime(.22f);
            Check(host.Requests==requests+1&&!take.GetComponent<FreezerButtonMotion>().Playing,"take callback once after bounce");
            host.Complete(page.Pending);host.Open();yield return null;
            var put=page.FindCard("ING-HAM").putButton;requests=host.Requests;yield return Hover(put);
            Click(put);put.onClick.Invoke();yield return new WaitForSecondsRealtime(.1f);
            Check(put.GetComponent<FreezerButtonMotion>().Playing&&host.Requests==requests,"put waits for bounce before callback");
            yield return new WaitForSecondsRealtime(.22f);
            Check(host.Requests==requests+1&&!put.GetComponent<FreezerButtonMotion>().Playing,"put callback once after bounce");
            host.Complete(page.Pending);

            foreach(var button in new[]{host.openButton,host.emptyHandsButton,host.bowlButton,host.otherButton,host.restockButton,host.unlockButton})
            {
                yield return Hover(button);int actions=host.ToolActions;
                Click(button);button.onClick.Invoke();yield return new WaitForSecondsRealtime(.1f);
                Check(button.GetComponent<FreezerButtonMotion>().Playing&&host.ToolActions==actions,"tool waits for bounce "+button.name);
                yield return new WaitForSecondsRealtime(.22f);
                Check(host.ToolActions==actions+1&&!button.GetComponent<FreezerButtonMotion>().Playing,"tool callback once "+button.name);
            }
            yield return Hover(page.backButton);Click(page.backButton);yield return new WaitForSecondsRealtime(.1f);
            Check(page.IsOpen&&page.backButton.GetComponent<FreezerButtonMotion>().Playing,"back waits for bounce");
            yield return new WaitForSecondsRealtime(.22f);Check(!page.IsOpen,"back closes after bounce");host.Open();yield return null;
            Check(Mathf.Abs(page.backButton.transform.localScale.x-1)<.005f&&Mathf.Abs(page.titleHover.transform.localScale.x-1)<.005f,"reopen resets header scales");

            // Hide preview tools and return to the original four cards for owner review.
            var state=host.State.Clone();foreach(var stock in state.stocks)if(stock.itemId=="ING-PREVIEW-NEW")stock.unlocked=false;
            state.hand=new FreezerHand();host.SetSnapshot(state);host.Open();host.tools.SetActive(false);
            page.scroll.verticalNormalizedPosition=1;yield return new WaitForSecondsRealtime(.3f);Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(directory,"freezer-title-fixed.png"));yield return new WaitForSecondsRealtime(.2f);
            File.WriteAllText(Path.Combine(directory,"motion-result.json"),"{\"passed\":"+passed+",\"failed\":0,\"scope\":\"title and button hover-click-exit only\",\"unity\":\""+Application.unityVersion+"\"}");
            Debug.Log("NINI_FREEZER_MOTION_COMPLETE "+passed);host.tools.SetActive(true);Time.timeScale=1;module.enabled=true;
            #if !UNITY_EDITOR
            Application.Quit(0);
            #endif
        }
    }
}
