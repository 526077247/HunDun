using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace HunDun
{
    public class UIButton : UIBaseContainer, IOnDestroy
    {
        Action onclick;
        BaseButton button;

        #region override

        public void OnDestroy()
        {
            if (this.onclick != null)
                this.button.Pressed -= this.onclick;
            this.onclick = null;
        }

        #endregion

        void ActivatingComponent()
        {
            if (this.button == null)
            {
                this.button = this.GetTransform() as BaseButton;
                if (this.button == null)
                {
                    Log.Error($"添加UI侧组件UIButton时，物体{this.GetTransform().Name}不是Button组件");
                }
            }
        }

        public void SetOnClick(Action callback)
        {
            this.ActivatingComponent();
            this.RemoveOnClick();
            this.onclick = () =>
            {
                //SoundComponent.Instance.PlaySound("Audio/Common/Click.mp3");
                callback?.Invoke();
            };
            this.button.Pressed += this.onclick;
        }

        public void RemoveOnClick()
        {
            if (this.onclick != null)
                this.button.Pressed -= this.onclick;
            this.onclick = null;
        }

        public void SetInteractable(bool flag)
        {
            this.ActivatingComponent();
            this.button.Disabled = !flag;
        }

        public void SetColor(string colorStr)
        {
            if (string.IsNullOrEmpty(colorStr)) return;
            if (!colorStr.StartsWith("#")) colorStr = "#" + colorStr;
            if (Color.HtmlIsValid(colorStr))
            {
                this.ActivatingComponent();
                this.button.Modulate = new Color(colorStr);
            }
            else
            {
                Log.Error("Set image color error, color is " + colorStr);
            }
        }

        public void SetColor(Color color)
        {
            this.ActivatingComponent();
            this.button.Modulate = color;
        }


        public void SetAlpha(float a)
        {
            this.ActivatingComponent();
            this.button.Modulate = new Color(this.button.Modulate.R, this.button.Modulate.G,
                this.button.Modulate.B, a);
        }
    }
}