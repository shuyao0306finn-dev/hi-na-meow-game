using System.Collections;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckPawCursor(){
 yield return new WaitForSecondsRealtime(.6f);
 TutorialRequire(pawCursorApplied && pawCursor && pawCursor.width==48 && pawCursor.height==48 && pawCursor.isReadable,"native paw cursor loads from transparent readable texture");
 TutorialRequire(pawCursor.GetPixel(0,0).a==0 && pawCursor.GetPixel((int)PawCursorHotspot.x,47-(int)PawCursorHotspot.y).a>.9f,"click hotspot sits on opaque upper toe with transparent canvas corners");
 TutorialRequire(Cursor.visible && Cursor.lockState==CursorLockMode.None,"opening menu exposes paw cursor");
 SetCursor(true);TutorialRequire(!Cursor.visible && Cursor.lockState==CursorLockMode.Locked,"normal gameplay lock still hides cursor");SetCursor(false);TutorialRequire(Cursor.visible && pawCursorApplied,"released cursor restores same paw asset");
 var menu=openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);ClickCookingHud(menu.openBusinessButton);yield return new WaitForSecondsRealtime(.5f);
 TutorialRequire(PlayerSelectionOpen && Cursor.visible && pawCursorApplied,"real pointer click opens selection with paw cursor retained");
 }
 }
}
