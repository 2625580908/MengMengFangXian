using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CuteDefense.Chapter1
{
    [RequireComponent(typeof(DemoWorldUI))]
    public sealed partial class ChapterSelectMenu : MonoBehaviour
    {
        [Serializable] sealed class Stage
        {
            public string title;
            public string scene;
            public Texture2D preview;
        }

        [Serializable] sealed class Chapter
        {
            public string title;
            public bool unlocked;
            public Stage[] stages;
        }

        [SerializeField] Canvas canvas;
        [SerializeField] Font font;
        [SerializeField] Sprite rounded;
        [SerializeField] Chapter[] chapters;
        RectTransform page;
        int chapterPage, stagePage;
        bool loading;

        const int ChaptersPerPage = 3, StagesPerPage = 4;
        static readonly Color Ink = new Color32(12, 26, 23, 255);
        static readonly Color Forest = new Color32(19, 39, 32, 255);
        static readonly Color Card = new Color32(30, 61, 48, 255);
        static readonly Color Edge = new Color32(55, 82, 68, 255);
        static readonly Color Dark = new Color32(21, 37, 33, 255);
        static readonly Color Gold = new Color32(239, 200, 127, 255);
        static readonly Color Paper = new Color32(255, 243, 219, 255);
        static readonly Color Pale = new Color32(183, 209, 192, 255);
        static readonly Color Muted = new Color32(145, 169, 159, 255);

        static string returnFrom;
        public static void AddVictoryChoice(GameObject panel,Button replay,Button menu)
        {
            if(!panel||!replay||!menu||panel.transform.Find("Chapter selection"))return;
            var chapter=Instantiate(Resources.Load<Button>("ChapterReturnButton"),menu.transform.parent,false);
            chapter.name="Chapter selection";
            var reference=(RectTransform)menu.transform;
            void Place(Button button,float offset){
                var r=(RectTransform)button.transform;r.anchorMin=reference.anchorMin;r.anchorMax=reference.anchorMax;
                r.pivot=reference.pivot;r.sizeDelta=new Vector2(reference.sizeDelta.x,86);
                r.anchoredPosition=new Vector2(reference.anchoredPosition.x,offset);
            }
            Place(replay,-140);Place(chapter,-242);Place(menu,-344);
            chapter.onClick.AddListener(ReturnToStageList);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetReturn() => returnFrom=null;
        public static void ReturnToStageList()
        {
            returnFrom=SceneManager.GetActiveScene().name;
            Time.timeScale=1;
            SceneManager.LoadScene("START");
        }
        void Awake()
        {
            var scene=returnFrom; returnFrom=null;
            if(!string.IsNullOrEmpty(scene) && chapters!=null)
                for(int i=0;i<chapters.Length;i++)
                    if(IsAvailable(chapters[i])){
                        int j=Array.FindIndex(chapters[i].stages,s=>s!=null && s.scene==scene);
                        if(j>=0){chapterPage=i/ChaptersPerPage;stagePage=j/StagesPerPage;ShowStages(i);return;}
                    }
            ShowChapters();
        }

        void StartPage(string name, string eyebrow, string heading)
        {
            if (page != null)
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = RectOf(canvas.transform, name, 0, 0, 960, 650);
            Block(page, "Frame", 12, 12, 936, 626, Edge, true);
            Block(page, "Background", 14, 14, 932, 622, Ink, true);
            Block(page, "Header marker", 44, 43, 20, 4, Gold);
            Label(page, eyebrow, 76, 31, 565, 30, 19, Gold);
            Label(page, heading, 44, 66, 630, 58, 47, Paper, bold: true);
            Block(page, "Header divider", 44, 139, 872, 2, Edge);
        }

        void ShowChapters()
        {
            StartPage("Chapters", "萌萌防线   /   世界地图", "选择章节");
            GuideButton(page,"Open field guide","萌萌图鉴  >",708,58,208,56,()=>GuideIntro(),true);
            Label(page, "章节目录", 44, 158, 326, 32, 22, Pale, bold: true);
            int count = chapters?.Length ?? 0;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)ChaptersPerPage));
            for (int j = 0; j < ChaptersPerPage && chapterPage * ChaptersPerPage + j < count; j++)
            {
                int index = chapterPage * ChaptersPerPage + j;
                var chapter = chapters[index];
                bool available = IsAvailable(chapter);
                int y = 198 + 108 * j;
                var button = MakeButton(page, $"Chapter {index + 1}", 44, y, 326, 82, available ? Card : Dark,
                    available ? () => OpenChapter(index) : null);
                Block(button.transform, "Number field", 12, 13, 56, 56, available ? Forest : Ink, true);
                Label(button.transform, $"{index + 1:00}", 12, 13, 56, 56, 26, available ? Gold : Muted, TextAnchor.MiddleCenter, true);
                Label(button.transform, chapter?.title ?? $"章节 {index + 1:00}", 86, 12, 198, 31, 22, available ? Paper : Muted, bold: true);
                Label(button.transform, available ? $"{chapter.stages.Length} 个关卡" : "尚未开放", 86, 45, 180, 25, 19, available ? Pale : Muted);
                if (!available) Lock(button.transform, 285, 29);
                else Label(button.transform, ">", 290, 18, 23, 46, 24, Gold, TextAnchor.MiddleCenter);
            }
            Pager(chapterPage, pages, 44, 532, 326, delta => { chapterPage += delta; ShowChapters(); });
            int start = chapterPage * ChaptersPerPage;
            int featured = Array.FindIndex(chapters ?? Array.Empty<Chapter>(), Mathf.Min(start, count), Mathf.Min(ChaptersPerPage, count - start), IsAvailable);
            if (featured >= 0)
            {
                var chapter = chapters[featured];
                var hero = MakeButton(page, "Enter featured chapter", 392, 164, 524, 408, Card, () => OpenChapter(featured));
                Picture(hero.transform, chapter.stages[0]?.preview, 10, 10, 504, 281);
                Block(hero.transform, "Preview tag", 24, 24, 122, 34, Ink, true);
                Label(hero.transform, "实景预览", 24, 24, 122, 34, 19, Paper, TextAnchor.MiddleCenter);
                Label(hero.transform, chapter.title, 24, 303, 335, 43, 34, Paper, bold: true);
                Label(hero.transform, $"{chapter.stages.Length} 个关卡可游玩", 25, 349, 300, 32, 22, Pale);
                Block(hero.transform, "Action pill", 366, 328, 134, 49, Gold, true);
                Label(hero.transform, "进入章节", 366, 328, 134, 49, 22, Ink, TextAnchor.MiddleCenter, true);
            }
            else
            {
                var panel = Block(page, "Locked chapters", 392, 164, 524, 374, Dark, true);
                Lock(panel.transform, 249, 123);
                Label(panel.transform, "本页章节尚未开放", 24, 163, 476, 54, 34, Paper, TextAnchor.MiddleCenter, true);
                Label(panel.transform, "返回前一页，继续已开放的冒险", 24, 231, 476, 40, 22, Muted, TextAnchor.MiddleCenter);
            }
        }

        void OpenChapter(int index)
        {
            if (!IsAvailable(chapters[index])) return;
            stagePage = 0;
            ShowStages(index);
        }

        void ShowStages(int index)
        {
            var chapter = chapters[index];
            StartPage("Stages", $"萌萌防线   /   章节 {index + 1:00}", chapter.title);
            var back = MakeButton(page, "Back to chapters", 741, 66, 175, 48, Card, ShowChapters);
            Label(back.transform, "返回章节", 0, 0, 175, 48, 24, Paper, TextAnchor.MiddleCenter);
            int start = stagePage * StagesPerPage;
            for (int j = 0; j < StagesPerPage && start + j < chapter.stages.Length; j++)
            {
                int number = start + j + 1;
                var stage = chapter.stages[start + j];
                bool available = CanLoad(stage);
                var button = MakeButton(page, $"Stage {index + 1}-{number}", 44 + j % 2 * 446, 166 + j / 2 * 202,
                    426, 184, available ? Card : Dark, available ? () => Load(stage) : null);
                if (available)
                {
                    button.transition = Selectable.Transition.None;
                    Block(button.transform, "Card face", 2, 2, 422, 180, Card, true);
                }
                Picture(button.transform, stage?.preview, 10, 10, 229, 164);
                Label(button.transform, $"关卡  {index + 1}-{number}", 253, 19, 158, 31, 20, Gold);
                Label(button.transform, stage?.title ?? "关卡筹备中", 253, 56, 161, 44, 31, Paper, bold: true);
                var pill = Block(button.transform, "Action pill", 253, 126, 144, 36, Forest, true);
                var caption = Label(button.transform, available ? "进入关卡  >" : "尚未开放", 253, 126, 144, 36, 21, available ? Pale : Muted, TextAnchor.MiddleCenter);
                if (available) button.gameObject.AddComponent<StageCardFeedback>().Bind(button.image, pill, caption);
            }
            Label(page, $"共 {chapter.stages.Length} 个关卡", 44, 582, 260, 32, 20, Muted);
            Pager(stagePage, Mathf.CeilToInt(chapter.stages.Length / (float)StagesPerPage), 590, 577, 326,
                delta => { stagePage += delta; ShowStages(index); });
        }

        void Pager(int current, int count, int x, int y, int width, Action<int> turn)
        {
            if (count <= 1) return;
            var prev = MakeButton(page, "Previous page", x, y, 92, 40, Card, current > 0 ? () => turn(-1) : null);
            var next = MakeButton(page, "Next page", x + width - 92, y, 92, 40, Card, current + 1 < count ? () => turn(1) : null);
            Label(prev.transform, "上一页", 0, 0, 92, 40, 20, current > 0 ? Paper : Muted, TextAnchor.MiddleCenter);
            Label(next.transform, "下一页", 0, 0, 92, 40, 20, current + 1 < count ? Paper : Muted, TextAnchor.MiddleCenter);
            Label(page, $"{current + 1} / {count}", x + 92, y, width - 184, 40, 21, Pale, TextAnchor.MiddleCenter);
        }

        static bool CanLoad(Stage stage) => stage != null && !string.IsNullOrWhiteSpace(stage.scene) &&
            Application.CanStreamedLevelBeLoaded(stage.scene);
        static bool IsAvailable(Chapter chapter) => chapter != null && chapter.unlocked && chapter.stages is { Length: > 0 };

        void Load(Stage stage)
        {
            if (loading || !CanLoad(stage)) return;
            loading = true;
            Time.timeScale = 1;
            SceneManager.LoadScene(stage.scene);
        }

        static RectTransform RectOf(Transform parent, string name, int x, int y, int w, int h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        Image Block(Transform parent, string name, int x, int y, int w, int h, Color tint, bool round = false)
        {
            var image = RectOf(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = tint;
            image.raycastTarget = false;
            if (round && rounded != null) { image.sprite = rounded; image.type = Image.Type.Sliced; }
            return image;
        }

        Button MakeButton(Transform parent, string name, int x, int y, int w, int h, Color tint, Action action)
        {
            var image = Block(parent, name, x, y, w, h, tint, true);
            image.raycastTarget = action != null;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = action != null;
            var colors = button.colors;
            // The multiplier lets the hover tint brighten the existing card color.
            colors.colorMultiplier = 1.3f;
            float normal = 1 / colors.colorMultiplier;
            colors.normalColor = colors.disabledColor = new Color(normal, normal, normal, normal);
            colors.highlightedColor = colors.selectedColor = new Color(1, 1, 1, normal);
            colors.pressedColor = new Color(.60f, .64f, .60f, normal);
            colors.fadeDuration = .08f;
            button.colors = colors;
            if (action != null) button.onClick.AddListener(() => action());
            return button;
        }

        Text Label(Transform parent, string text, int x, int y, int w, int h, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = RectOf(parent, text, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        static void Picture(Transform parent, Texture2D texture, int x, int y, int w, int h)
        {
            if (texture == null) return;
            var picture = RectOf(parent, "Map preview", x, y, w, h).gameObject.AddComponent<RawImage>();
            picture.texture = texture;
            picture.raycastTarget = false;
            float ratio = (w / (float)h) / (texture.width / (float)texture.height);
            picture.uvRect = ratio < 1 ? new Rect((1 - ratio) / 2, 0, ratio, 1)
                : new Rect(0, (1 - 1 / ratio) / 2, 1, 1 / ratio);
        }

        void Lock(Transform parent, int x, int y)
        {
            Block(parent, "Lock shackle", x + 4, y, 17, 17, Muted);
            Block(parent, "Lock opening", x + 7, y + 3, 11, 11, Dark);
            Block(parent, "Lock body", x, y + 10, 25, 16, Muted);
            Block(parent, "Lock keyhole", x + 11, y + 14, 3, 7, Dark);
        }
    }

    internal sealed class StageCardFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        readonly System.Collections.Generic.HashSet<int> inside = new();
        readonly System.Collections.Generic.HashSet<int> down = new();
        Image rim, pill;
        Text caption;
        Color idleRim, idlePill, idleText;
        public void Bind(Image r, Image p, Text t)
        {
            rim=r; pill=p; caption=t;
            idleRim=r.color; idlePill=p.color; idleText=t.color;
        }
        public void OnPointerEnter(PointerEventData e) { inside.Add(e.pointerId); Paint(); }
        public void OnPointerExit(PointerEventData e) { inside.Remove(e.pointerId); down.Remove(e.pointerId); Paint(); }
        public void OnPointerDown(PointerEventData e) { if(inside.Contains(e.pointerId))down.Add(e.pointerId); Paint(); }
        public void OnPointerUp(PointerEventData e) { down.Remove(e.pointerId); Paint(); }
        void OnDisable() { inside.Clear(); down.Clear(); Paint(); }
        void Paint()
        {
            if(!rim)return;
            bool active=inside.Count>0;
            Color gold=down.Count>0?new Color32(217,171,96,255):new Color32(239,200,127,255);
            rim.color=active?gold:idleRim;
            pill.color=active?gold:idlePill;
            caption.color=active?new Color32(26,45,35,255):idleText;
        }
    }
}
