using System;
using System.Collections;
using System.IO;
using System.Linq;
using NiniUI.Integration;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    // Keeps TabletState open throughout camera/album use, sharing its existing pause source.
    public sealed class TabletPhotoView : MonoBehaviour
    {
        KitchenGame game;
        TabletDesktopKitchenBridge bridge;
        RectTransform root;
        Text title, status;
        RawImage picture;
        Button shutter, previous, next;
        Texture2D image;
        string[] files = new string[0];
        int index;
        bool cameraMode;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFieldOfView, cameraYaw, cameraPitch;
        public bool IsOpen { get; private set; }
        public bool IsCameraOpen => IsOpen && cameraMode;
        public bool Busy { get; private set; }
        public string LastSavedPath { get; private set; }
        public int PhotoCount => files.Length;
        public string PhotoDirectory { get; private set; }

        internal void Bind(KitchenGame owner, TabletDesktopKitchenBridge adapter, Canvas canvas, string evidenceDirectory)
        {
            game = owner; bridge = adapter;
            bool check = Array.IndexOf(Environment.GetCommandLineArgs(), "-opening-ui-smoke") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-reviews-ui-only") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-reviews-visual-only") >= 0;
            PhotoDirectory = check ? Path.Combine(evidenceDirectory, "SavedPhotos") :
                Path.Combine(Application.persistentDataPath, "Photos");
            root = Panel("Tablet camera and album", canvas.transform, Vector2.zero, Vector2.one);
            var backdrop = root.gameObject.AddComponent<Image>();
            backdrop.color = new Color(.12f, .14f, .12f, .94f);
            title = Label("Title", root, "", 30, new Vector2(.1f, .88f), new Vector2(.9f, .98f));
            status = Label("Status", root, "", 21, new Vector2(.08f, .10f), new Vector2(.92f, .19f));
            var photoArea = Panel("Photo area", root, new Vector2(.08f, .2f), new Vector2(.92f, .86f));
            var photo = Panel("Photo", photoArea, Vector2.zero, Vector2.one);
            picture = photo.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            var fit = photo.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            shutter = Button("Shutter", "拍照", new Vector2(.4f, .02f), new Vector2(.6f, .09f), TakePhoto);
            previous = Button("Previous", "上一张", new Vector2(.15f, .02f), new Vector2(.3f, .09f), () => Select(index - 1));
            next = Button("Next", "下一张", new Vector2(.7f, .02f), new Vector2(.85f, .09f), () => Select(index + 1));
            Button("Back", "返回平板", new Vector2(.02f, .9f), new Vector2(.18f, .98f), Close);
            root.gameObject.SetActive(false);
        }

        public void OpenCamera() => Open(true);
        public void OpenAlbum() => Open(false);

        void Open(bool camera)
        {
            if (IsOpen || !game.started || !game.tablet.IsOpen) return;
            IsOpen = true; cameraMode = camera;
            savedPosition = game.world.cameraView.transform.position;
            savedRotation = game.world.cameraView.transform.rotation;
            savedFieldOfView = game.world.cameraView.fieldOfView;
            cameraYaw = savedRotation.eulerAngles.y;
            cameraPitch = Mathf.DeltaAngle(0f, savedRotation.eulerAngles.x);
            bridge.ExternalPageOpen = true;
            root.gameObject.SetActive(true);
            root.GetComponent<Image>().color = camera ? Color.clear : new Color(.12f, .14f, .12f, .94f);
            title.text = camera ? "自由拍照" : "相册";
            status.text = camera ? "WASD 移动　Q/E 升降　右键转向　滚轮变焦　Shift 加速" : "";
            shutter.gameObject.SetActive(camera);
            previous.gameObject.SetActive(!camera); next.gameObject.SetActive(!camera);
            picture.gameObject.SetActive(!camera);
            ClearImage();
            if (!camera) ReloadAlbum();
            bridge.Sync();
        }

        void Update()
        {
            if (!IsOpen) return;
            if (!game.started || !game.tablet.IsOpen || game.menuOpen || (game.M3ModalOpen && game.CurrentDayPhase != DayPhase.EndOptions)) { Close(); return; }
            if (!cameraMode || Busy || !Application.isFocused) return;
            var movement = new Vector3(Input.GetAxisRaw("Horizontal"),
                (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f),
                Input.GetAxisRaw("Vertical"));
            var look = Input.GetMouseButton(1) ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) : Vector2.zero;
            DriveCamera(movement, look, Input.GetAxis("Mouse ScrollWheel"),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Time.unscaledDeltaTime);
        }

        internal void DriveCamera(Vector3 movement, Vector2 look, float zoom, bool fast, float seconds)
        {
            if (!IsOpen || !cameraMode || Busy) return;
            var camera = game.world.cameraView;
            cameraYaw += look.x * 2.1f;
            cameraPitch = Mathf.Clamp(cameraPitch - look.y * 1.8f, -85f, 85f);
            camera.transform.rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);
            Vector3 direction = camera.transform.right * movement.x + Vector3.up * movement.y + camera.transform.forward * movement.z;
            camera.transform.position += Vector3.ClampMagnitude(direction, 1f) * (fast ? 5f : 2f) * Mathf.Max(0f, seconds);
            camera.fieldOfView = Mathf.Clamp(camera.fieldOfView - zoom * 20f, 25f, 90f);
        }

        public bool TryBack()
        {
            if (!IsOpen) return false;
            Close(); return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            StopAllCoroutines(); Busy = false;
            shutter.interactable = true;
            game.world.cameraView.transform.SetPositionAndRotation(savedPosition, savedRotation);
            game.world.cameraView.fieldOfView = savedFieldOfView;
            IsOpen = false;
            bridge.ExternalPageOpen = false;
            root.gameObject.SetActive(false);
            ClearImage();
            bridge.Sync();
        }

        public void TakePhoto()
        {
            if (!IsOpen || !cameraMode || Busy) return;
            StartCoroutine(SavePhoto());
        }

        IEnumerator SavePhoto()
        {
            Busy = true; shutter.interactable = false;
            LastSavedPath = null;
            // -batchmode has no presentation pass, so WaitForEndOfFrame never resumes there;
            // the automated opening smoke would otherwise hang with Busy=true forever.
            if (Application.isBatchMode) yield return null;
            else yield return new WaitForEndOfFrame();
            Camera camera = game.world.cameraView;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), 24);
            Texture2D photo = null;
            try
            {
                // The game's Overlay Canvas is excluded from camera.Render().
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                photo = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                photo.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                photo.Apply();
                Directory.CreateDirectory(PhotoDirectory);
                string path = Path.Combine(PhotoDirectory, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".jpg");
                File.WriteAllBytes(path, photo.EncodeToJPG(92));
                LastSavedPath = path;
                status.text = "照片已保存，可返回平板打开相册查看。";
            }
            catch (Exception error)
            {
                Debug.LogWarning("Photo save failed: " + error.Message);
                status.text = "照片未能保存，请检查空间后重试。";
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (photo) Destroy(photo);
                Busy = false; shutter.interactable = true;
            }
        }

        void ReloadAlbum()
        {
            try
            {
                files = Directory.Exists(PhotoDirectory) ? Directory.GetFiles(PhotoDirectory, "*.jpg")
                    .OrderByDescending(Path.GetFileName).ToArray() : new string[0];
                Select(0);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Album load failed: " + error.Message);
                files = new string[0]; status.text = "暂时无法读取相册，返回后可重试。";
            }
        }

        void Select(int selected)
        {
            ClearImage();
            if (files.Length == 0)
            {
                picture.gameObject.SetActive(false);
                previous.interactable = next.interactable = false;
                status.text = "相册还是空的，先去拍一张厨房照片吧。";
                return;
            }
            index = Mathf.Clamp(selected, 0, files.Length - 1);
            previous.interactable = index > 0; next.interactable = index + 1 < files.Length;
            try
            {
                image = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!image.LoadImage(File.ReadAllBytes(files[index]))) throw new IOException("Invalid image");
                picture.texture = image;
                picture.GetComponent<AspectRatioFitter>().aspectRatio = (float)image.width / image.height;
                picture.gameObject.SetActive(true);
                status.text = (index + 1) + " / " + files.Length + "　" + Path.GetFileNameWithoutExtension(files[index]);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Photo load failed: " + error.Message);
                picture.gameObject.SetActive(false);
                status.text = "这张照片无法读取，请切换其他照片。";
            }
        }

        void ClearImage()
        {
            picture.texture = null;
            if (image) Destroy(image);
            image = null;
        }

        static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.layer = LayerMask.NameToLayer("UI");
            return rect;
        }

        Text Label(string name, Transform parent, string text, int size, Vector2 min, Vector2 max)
        {
            var label = Panel(name, parent, min, max).gameObject.AddComponent<Text>();
            label.font = bridge.page.dayText.font; label.text = text; label.fontSize = size;
            label.color = Color.white; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .8f);
            return label;
        }

        Button Button(string name, string text, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action, bool genericClick = true)
        {
            var rect = Panel(name, root, min, max);
            rect.gameObject.AddComponent<Image>().color = new Color(.37f, .28f, .19f, .96f);
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (!KitchenAudioUi.CanAccept(button)) return;
                action();
                // No dedicated shutter clip is bound yet; accepted controls share one click.
                if (genericClick) KitchenAudioUi.PlayAccepted(button, "photo." + name);
            });
            Label("Label", rect, text, 25, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
