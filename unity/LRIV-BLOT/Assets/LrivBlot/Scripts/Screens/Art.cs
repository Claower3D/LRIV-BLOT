using LrivBlot.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
    /// Полноэкранная картинка-сцена: размытая подложка на весь экран и сама картинка,
    /// вписанная без обрезки. Элементы ставятся по пикселям исходной картинки.
    public class ArtScene
    {
        public RectTransform Frame;   // прямоугольник картинки (масштабируется вместе с ней)
        public Image Picture;
        readonly float w, h;

        public ArtScene(RectTransform root, string image, string blur)
        {
            var back = UI.Cover(root, Theme.Image(blur), "Backdrop");
            back.raycastTarget = false;
            var shade = UI.Img(root, Theme.Radial(new Color(0, 0, 0, 0), new Color(0, 0, 0, .55f)), Color.white, "Vignette");
            shade.rectTransform.Stretch();
            shade.raycastTarget = false;

            var sprite = Theme.Image(image);
            w = sprite.rect.width;
            h = sprite.rect.height;
            Frame = UI.Node("Art", root);
            Frame.gameObject.AddComponent<ArtFit>().aspect = w / h;
            Picture = UI.Img(Frame, sprite, Color.white, "Picture");
            Picture.rectTransform.Stretch();
            Picture.raycastTarget = false;
        }

        /// Прямоугольник по пикселям картинки (x0,y0 — левый верхний угол, как в редакторе).
        public RectTransform At(string name, float x0, float y0, float x1, float y1, Transform parent = null)
        {
            var rt = UI.Node(name, parent ?? Frame);
            rt.anchorMin = new Vector2(x0 / w, 1 - y1 / h);
            rt.anchorMax = new Vector2(x1 / w, 1 - y0 / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// Точки в долях картинки (для искр): из пикселей.
        public Vector2[] Points(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2] / w, 1 - xy[i * 2 + 1] / h);
            return p;
        }
    }
}
