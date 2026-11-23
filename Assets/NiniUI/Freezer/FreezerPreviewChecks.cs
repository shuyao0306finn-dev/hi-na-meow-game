using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    public sealed class FreezerPreviewChecks:MonoBehaviour
    {
        public FreezerPreviewHost host;
        string directory;
        int passed;
        void Check(bool ok,string label)
        {
            if(!ok){File.WriteAllText(Path.Combine(directory,"failure.txt"),label);Debug.LogError("FREEZER_FAIL "+label);
                #if !UNITY_EDITOR
                Application.Quit(1);
                #endif
                throw new Exception(label);}
            passed++;Debug.Log("FREEZER_PASS "+label);
        }
        void Click(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            e.position=RectTransformUtility.WorldToScreenPoint(null,button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(e,hits);
            Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==button,"pointer reaches "+button.name);
            ExecuteEvents.Execute(button.gameObject,e,ExecuteEvents.pointerClickHandler);
        }
        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();bool run=Array.IndexOf(args,"-freezer-checks")>=0;
            bool focused=Array.IndexOf(args,"-freezer-motion-only")>=0;
            run|=focused;
            directory="D:/CodexProjects/outputs/nini-freezer-ui/checks-player";
            #if UNITY_EDITOR
            run=File.Exists("Library/nini-freezer-checks.request");if(run){focused=File.ReadAllText("Library/nini-freezer-checks.request").Trim()=="motion";File.Delete("Library/nini-freezer-checks.request");}
            directory="D:/CodexProjects/outputs/nini-freezer-ui/checks-editor";
            #endif
            int at=Array.IndexOf(args,"-freezer-output");if(at>=0&&at+1<args.Length)directory=args[at+1];
            if(run&&focused){var checks=gameObject.AddComponent<FreezerMotionChecks>();checks.host=host;yield return checks.Run(directory);yield break;}
            if(!run)yield break;Directory.CreateDirectory(directory);yield return new WaitForSecondsRealtime(.8f);
            var page=host.page;var module=EventSystem.current.GetComponent<StandaloneInputModule>();module.enabled=false;Time.timeScale=0;
            var initial=host.State.Clone();
            Check(page.Cards.Count==4,"four unlocked raw ingredient cards");
            Check(page.Cards.Select(c=>c.ItemId).SequenceEqual(new[]{"ING-HAM","ING-STRAWBERRY","ING-CREAM","ING-CHOCO"}),"source order and stable ids");
            Check(page.FindCard("FOOD-STRAWBERRY-JAM")==null,"processed strawberry jam not in raw storage list");
            Check(page.lockedCard.GetSiblingIndex()==page.content.childCount-1,"single locked teaser last");
            Check(page.FindCard("ING-HAM").takeButton.interactable&&!page.FindCard("ING-HAM").putButton.interactable,"empty hands can take ham only");
            Check(!page.FindCard("ING-CREAM").takeButton.interactable&&page.FindCard("ING-CREAM").status.text==FreezerPolicy.NeedBowl,"cream requires empty bowl with source copy");
            Check(!page.FindCard("ING-CHOCO").takeButton.interactable,"chocolate requires empty bowl");
            var titleEvent=new PointerEventData(EventSystem.current);
            titleEvent.position=RectTransformUtility.WorldToScreenPoint(null,page.titleHover.transform.TransformPoint(((RectTransform)page.titleHover.transform).rect.center));
            var titleHits=new List<RaycastResult>();EventSystem.current.RaycastAll(titleEvent,titleHits);
            Check(titleHits.Count>0&&titleHits[0].gameObject==page.titleHover.gameObject,"title receives hover without blocking back button");
            Check(page.titleHover.GetComponent<Button>()==null,"decorative title has no click action");
            var visibleTitle=page.titleHover.transform.Find("Title").GetComponent<Image>();
            Check(visibleTitle.sprite.rect.width==180&&visibleTitle.sprite.rect.height==82,"title artwork includes complete external stroke and padding");
            ExecuteEvents.Execute(page.titleHover.gameObject,titleEvent,ExecuteEvents.pointerEnterHandler);yield return new WaitForSecondsRealtime(.2f);
            Check(page.titleHover.transform.localScale.x>1.045f&&page.titleHover.transform.localScale.x<1.08f,"title grows around its center while paused");
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"title-hover.png"));yield return new WaitForSecondsRealtime(.1f);
            ExecuteEvents.Execute(page.titleHover.gameObject,titleEvent,ExecuteEvents.pointerExitHandler);yield return new WaitForSecondsRealtime(.2f);
            Check(Mathf.Abs(page.titleHover.transform.localScale.x-1)<.01f,"title restores when pointer exits");
            var blockedButton=page.FindCard("ING-CREAM").takeButton;page.RevealItem("ING-CREAM");yield return null;
            var blockedMotion=blockedButton.GetComponent<FreezerButtonMotion>();blockedMotion.OnPointerEnter(titleEvent);yield return new WaitForSecondsRealtime(.2f);
            Check(blockedButton.transform.localScale.x>1.045f&&!blockedButton.interactable,"disabled button also gives hover feedback");
            int blockedRequests=host.Requests;Click(blockedButton);yield return new WaitForSecondsRealtime(.1f);
            Check(blockedMotion.Playing,"disabled button visibly bounces");yield return new WaitForSecondsRealtime(.2f);
            Check(host.Requests==blockedRequests&&page.feedback.text==FreezerPolicy.NeedBowl,"disabled click only explains condition and never dispatches gameplay");
            blockedMotion.OnPointerExit(titleEvent);yield return new WaitForSecondsRealtime(.2f);Check(Mathf.Abs(blockedButton.transform.localScale.x-1)<.01f,"disabled button restores on exit");
            page.scroll.verticalNormalizedPosition=1;yield return null;
            var ham=page.FindCard("ING-HAM");var pointer=new PointerEventData(EventSystem.current);
            var motion=ham.takeButton.GetComponent<FreezerButtonMotion>();motion.OnPointerEnter(pointer);
            yield return new WaitForSecondsRealtime(.2f);
            Check(ham.takeButton.transform.localScale.x>1.045f&&ham.takeButton.transform.localScale.x<1.08f,"enabled hover grows subtly while paused");
            motion.OnPointerExit(pointer);yield return new WaitForSecondsRealtime(.2f);
            Check(Mathf.Abs(ham.takeButton.transform.localScale.x-1)<.01f,"hover exits and resets");
            int requests=host.Requests;host.holdResponses=true;int stock=host.State.Find("ING-HAM").amount;
            Click(ham.takeButton);ham.takeButton.onClick.Invoke();page.FindCard("ING-STRAWBERRY").takeButton.onClick.Invoke();
            Check(page.Busy&&host.State.Find("ING-HAM").amount==stock,"no optimistic inventory mutation");
            yield return new WaitForSecondsRealtime(.12f);Check(motion.Playing&&ham.takeButton.transform.localScale.x>1,"click visibly bounces while paused");
            yield return new WaitForSecondsRealtime(.2f);
            Check(!motion.Playing&&host.Requests==requests+1,"bounce ends and rapid clicks dispatch one request");
            var request=page.Pending;Check(request.Quantity==1,"take request quantity is always one");
            Check(host.Complete(request),"preview authority accepts real valid operation");
            Check(!page.IsOpen&&host.State.Find("ING-HAM").amount==stock-1&&host.State.hand.itemId=="ING-HAM"&&host.State.hand.units==1,"take decrements exactly one closes and holds one ingredient");
            Check(!host.Complete(request)&&!page.Resolve(request.RequestId,true,host.State),"duplicate transaction and result ignored");
            host.Open();yield return null;Check(page.FindCard("ING-HAM").putButton.interactable&&!page.FindCard("ING-HAM").takeButton.interactable,"held raw ham can only return matching food");
            Check(!page.FindCard("ING-STRAWBERRY").putButton.interactable,"cannot return ham into strawberry");
            page.scroll.verticalNormalizedPosition=.9f;page.scroll.StopMovement();yield return null;
            float position=page.content.anchoredPosition.y;requests=host.Requests;
            Click(page.FindCard("ING-HAM").putButton);yield return new WaitForSecondsRealtime(.3f);request=page.Pending;
            Check(host.Requests==requests+1&&request.Quantity==1,"put dispatches one unit");host.Complete(request);
            Check(page.IsOpen&&host.State.Find("ING-HAM").amount==stock&&host.State.hand.kind==FreezerHandKind.EmptyHands,"put keeps page open increases one and clears held raw item");
            Check(Mathf.Abs(page.content.anchoredPosition.y-position)<.2f,"put retains scroll position");
            page.scroll.verticalNormalizedPosition=0;yield return null;page.Close();host.Open();yield return null;
            Check(page.scroll.verticalNormalizedPosition>.999f,"reopening starts at top");

            var zero=host.State.Clone();zero.Find("ING-HAM").amount=0;zero.revision++;host.SetSnapshot(zero);yield return null;
            Check(page.FindCard("ING-HAM")!=null&&!page.FindCard("ING-HAM").takeButton.interactable&&page.FindCard("ING-HAM").status.text==FreezerPolicy.OutOfStock,"zero stock stays visible with restock prompt");
            host.SetHand(new FreezerHand {kind=FreezerHandKind.Ingredient,itemId="ING-HAM",batchId="raw-batch",units=1});
            Check(page.FindCard("ING-HAM").putButton.interactable,"zero stock permits matching raw return");
            var full=host.State.Clone();full.Find("ING-HAM").amount=10;full.revision++;host.SetSnapshot(full);
            Check(!page.FindCard("ING-HAM").putButton.interactable&&page.FindCard("ING-HAM").status.text==FreezerPolicy.Full,"full storage blocks put");
            full=host.State.Clone();full.Find("ING-HAM").amount=9;full.Find("ING-HAM").reservedSlots=1;full.revision++;host.SetSnapshot(full);
            Check(!page.FindCard("ING-HAM").putButton.interactable,"pending delivery reserves capacity");
            host.SetHand(new FreezerHand {kind=FreezerHandKind.OtherObject});Check(!page.FindCard("ING-HAM").takeButton.interactable,"hands occupied prevents raw pickup");
            host.SetSnapshot(initial);host.SetHand(new FreezerHand {kind=FreezerHandKind.EmptyBowl});
            Check(!page.FindCard("ING-HAM").takeButton.interactable&&page.FindCard("ING-CREAM").takeButton.interactable&&page.FindCard("ING-CHOCO").takeButton.interactable,"empty bowl only accepts bowl-based raw portions");
            page.RevealItem("ING-CREAM");yield return null;int cream=host.State.Find("ING-CREAM").amount;
            Click(page.FindCard("ING-CREAM").takeButton);yield return new WaitForSecondsRealtime(.3f);host.Complete(page.Pending);
            Check(!page.IsOpen&&host.State.hand.inBowl&&!host.State.hand.processed&&host.State.Find("ING-CREAM").amount==cream-1,"cream pickup puts one unwhipped portion into original empty bowl");
            host.Open();page.RevealItem("ING-CREAM");yield return null;
            Click(page.FindCard("ING-CREAM").putButton);yield return new WaitForSecondsRealtime(.3f);host.Complete(page.Pending);
            Check(page.IsOpen&&host.State.hand.kind==FreezerHandKind.EmptyBowl&&host.State.Find("ING-CREAM").amount==cream,"cream return retains empty bowl");
            host.SetHand(new FreezerHand {kind=FreezerHandKind.Ingredient,itemId="ING-CREAM",inBowl=true,processed=true});
            Check(!page.FindCard("ING-CREAM").putButton.interactable,"whipped cream cannot return as raw cream");
            host.SetHand(new FreezerHand {kind=FreezerHandKind.Ingredient,itemId="ING-CHOCO",inBowl=true,used=true});
            Check(!page.FindCard("ING-CHOCO").putButton.interactable,"used chocolate portion cannot return");
            host.SetHand(new FreezerHand {kind=FreezerHandKind.Ingredient,itemId="ING-HAM",units=2});
            Check(!page.FindCard("ING-HAM").putButton.interactable,"stacked units cannot bypass single-unit condition");

            host.SetSnapshot(initial);host.Open();yield return null;
            var wheel=new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-5)};
            ExecuteEvents.Execute(page.scroll.gameObject,wheel,ExecuteEvents.scrollHandler);yield return null;
            Check(page.content.anchoredPosition.y>100&&page.thermometer.Progress>0,"mouse wheel scrolls list and thermometer together");
            page.scroll.verticalNormalizedPosition=0;yield return null;
            Check(page.thermometer.Progress>.99f,"thermometer reaches end with list");
            var thermometerEvent=new PointerEventData(EventSystem.current);
            thermometerEvent.position=RectTransformUtility.WorldToScreenPoint(null,page.thermometer.image.rectTransform.TransformPoint(new Vector3(59,-30,0)));
            page.thermometer.OnPointerDown(thermometerEvent);yield return null;
            Check(page.scroll.verticalNormalizedPosition>.95f,"thermometer supports pointer navigation");

            host.Open();yield return null;Click(page.FindCard("ING-HAM").takeButton);page.Close();
            yield return new WaitForSecondsRealtime(.3f);requests=host.Requests;
            Check(!page.IsOpen&&!page.Busy,"closing cancels visual pending operation");
            host.Open();yield return null;Click(page.FindCard("ING-HAM").takeButton);yield return new WaitForSecondsRealtime(.3f);request=page.Pending;
            var changed=host.State.Clone();changed.hand.kind=FreezerHandKind.OtherObject;changed.revision++;host.SetSnapshot(changed);host.Complete(request);
            Check(page.IsOpen&&!page.Busy&&page.feedback.text.Contains("变化"),"changed hand/revision fails atomically and leaves UI open");
            Check(host.State.Find("ING-HAM").amount==initial.Find("ING-HAM").amount,"failed operation does not decrement stock");

            host.SetSnapshot(initial);host.AddPreviewFood();yield return null;
            Check(page.Cards.Count==5&&page.FindCard("ING-PREVIEW-NEW")!=null,"catalog-only new ingredient generates another card");
            Check(page.lockedCard.GetSiblingIndex()==page.content.childCount-1,"locked teaser stays last after extension");
            var locked=host.State.Clone();locked.Find("ING-STRAWBERRY").unlocked=false;locked.revision++;host.SetSnapshot(locked);yield return null;
            Check(page.FindCard("ING-STRAWBERRY")==null&&page.Cards.Count==4,"locked ingredient hidden behind single teaser");
            var catalog=host.catalog;
            catalog.foods.Add(new FreezerFood {id="ING-LONG",displayName="很长的新食材测试名字",description=string.Concat(Enumerable.Repeat("【生鲜】这是一段用于检查自动换行的较长说明，库存和按钮必须保持可见。",5)),icon=catalog.foods[0].icon,sortOrder=6});
            var extended=host.State.Clone();extended.stocks=extended.stocks.Concat(new[]{new FreezerStock {itemId="ING-LONG",amount=1,unlocked=true}}).ToArray();extended.revision++;host.SetSnapshot(extended);yield return null;
            var longCard=page.FindCard("ING-LONG");
            Check(longCard.Height>226&&longCard.description.rectTransform.anchoredPosition.y+longCard.description.rectTransform.rect.yMin>-longCard.Height+70,"long description expands card without overlapping controls");
            Check(!page.Apply(initial),"stale snapshot does not roll inventory back");
            Check(host.recorded.All(r=>r.Quantity==1),"every recorded take and put fixed to one unit");
            foreach(var button in new[]{host.openButton,host.emptyHandsButton,host.bowlButton,host.otherButton,host.restockButton,host.unlockButton})
            {
                var effect=button.GetComponent<FreezerButtonMotion>();effect.OnPointerEnter(pointer);yield return new WaitForSecondsRealtime(.2f);
                Check(button.transform.localScale.x>1.045f,"all preview buttons hover "+button.name);
                int actions=host.ToolActions;Click(button);button.onClick.Invoke();
                Check(host.ToolActions==actions&&effect.Playing,"button logic waits for click feedback "+button.name);
                yield return new WaitForSecondsRealtime(.3f);
                Check(host.ToolActions==actions+1&&!effect.Playing,"button bounce ends and executes once "+button.name);
                effect.OnPointerExit(pointer);yield return new WaitForSecondsRealtime(.2f);
                Check(Mathf.Abs(button.transform.localScale.x-1)<.01f,"button scale restores "+button.name);
            }
            page.backButton.GetComponent<FreezerButtonMotion>().OnPointerEnter(pointer);yield return new WaitForSecondsRealtime(.2f);
            Check(page.backButton.transform.localScale.x>1.045f,"back button hover grows");
            Click(page.backButton);yield return new WaitForSecondsRealtime(.1f);
            Check(page.IsOpen&&page.backButton.GetComponent<FreezerButtonMotion>().Playing,"back waits for visible bounce before close");
            yield return new WaitForSecondsRealtime(.2f);Check(!page.IsOpen,"back closes after bounce");host.Open();yield return null;
            Check(Mathf.Approximately(page.backButton.transform.localScale.x,1)&&Mathf.Approximately(page.titleHover.transform.localScale.x,1),"reopen restores header and back scales");

            // Return to the four official ingredients for visual evidence.
            page.catalog=host.catalog;var reset=initial.Clone();reset.revision=host.State.revision+1;host.SetSnapshot(reset);host.Open();host.tools.SetActive(false);
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1440,900),new Vector2Int(1280,720)})
            {
                Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.65f);Canvas.ForceUpdateCanvases();
                foreach(var card in page.Cards)
                {
                    Check(card.description.preferredHeight<=card.description.rectTransform.rect.height+1,"description fits "+card.ItemId+" "+size);
                    var iconMesh=card.icon.canvasRenderer.GetMesh();
                    if(iconMesh!=null&&iconMesh.vertexCount>0){var iv=iconMesh.vertices;var ib=new Bounds(iv[0],Vector3.zero);foreach(var v in iv)ib.Encapsulate(v);Check(Vector2.Distance(ib.center,card.icon.rectTransform.rect.center)<.15f,"food image centered in its frame "+card.ItemId);}
                    foreach(var glyph in card.GetComponentsInChildren<FreezerGlyphCenter>())
                    {var mesh=glyph.GetComponent<CanvasRenderer>().GetMesh();if(mesh==null||mesh.vertexCount==0)continue;var vertices=mesh.vertices;var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var v in vertices)bounds.Encapsulate(v);Check(Vector2.Distance(bounds.center,((RectTransform)glyph.transform).rect.center)<.15f,"button or stock glyphs centered "+glyph.name);}
                }
                yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(directory,"freezer-"+size.x+"x"+size.y+".png"));yield return new WaitForSecondsRealtime(.2f);
            }
            page.scroll.verticalNormalizedPosition=0;yield return new WaitForSecondsRealtime(.2f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"freezer-bottom.png"));yield return new WaitForSecondsRealtime(.2f);
            var empty=host.State.Clone();empty.Find("ING-HAM").amount=0;empty.revision++;host.SetSnapshot(empty);page.scroll.verticalNormalizedPosition=1;yield return new WaitForSecondsRealtime(.2f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"freezer-out-of-stock.png"));yield return new WaitForSecondsRealtime(.2f);
            reset=initial.Clone();reset.revision=host.State.revision+1;host.SetSnapshot(reset);host.Open();host.tools.SetActive(true);
            File.WriteAllText(Path.Combine(directory,"result.json"),"{\"passed\":"+passed+",\"failed\":0,\"foods\":4,\"unity\":\""+Application.unityVersion+"\"}");Debug.Log("NINI_FREEZER_CHECKS_COMPLETE "+passed);
            Time.timeScale=1;module.enabled=true;
            #if !UNITY_EDITOR
            Application.Quit(0);
            #endif
        }
    }
}
