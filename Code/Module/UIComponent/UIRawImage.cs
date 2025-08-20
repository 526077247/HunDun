using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace HunDun
{
    public class UIRawImage : UIBaseContainer,IOnCreate<string>,IOnDestroy
    {
        string texturePath;
        TextureRect image;
        // BgRawAutoFit bgRawAutoFit;

        // bool grayState;
        private int version;
        // private string cacheUrl;
        private bool isSetTexture;
        
        private Image base64texture;

        #region override

        public void OnCreate(string path)
        {
            SetTexturePath(path).Coroutine();
        }

        public void OnDestroy()
        {
            if (!string.IsNullOrEmpty(texturePath))
            {
                ImageLoaderManager.Instance?.ReleaseImage(texturePath);
                texturePath = null;
            }
            // if (!string.IsNullOrEmpty(cacheUrl))
            // {
            //     ImageLoaderManager.Instance?.ReleaseOnlineImage(cacheUrl);
            //     cacheUrl = null;
            // }

            if (isSetTexture)
            {
                this.image.Texture = null;
                isSetTexture = false;
                ClearBase64();
            }
        }
        #endregion
        
        void ActivatingComponent()
        {
            if (this.image == null)
            {
                this.image = this.GetTransform() as TextureRect;
                if (this.image == null)
                {
                    Log.Error($"添加UI侧组件UIRawImage时，物体{this.GetTransform().Name}不是TextureRect组件");
                }
                // this.bgRawAutoFit =this.GetTransform().GetScript().As<BgRawAutoFit>();
            }
        }
        public async ETTask SetTexturePath(string texturePath, bool setNativeSize = false)
        {
            version++;
            int thisVersion = version;
            if (texturePath == this.texturePath && !isSetTexture)
            {
                if (image != null) this.image.Visible = true;
                return;
            }

            this.ActivatingComponent();
            // if (this.bgRawAutoFit != null) this.bgRawAutoFit.enabled = false;
            this.image.Visible = false;
            var baseTexturePath = this.texturePath;
           
            if (string.IsNullOrEmpty(texturePath))
            {
                this.image.Texture = null;
                this.texturePath = texturePath;
                this.image.Visible = true;
                isSetTexture = false;
            }
            else
            {
                var texture = await ImageLoaderManager.Instance.LoadTextureAsync(texturePath);
                if (thisVersion != version)
                {
                    ImageLoaderManager.Instance.ReleaseImage(texturePath);
                    return;
                }
                this.texturePath = texturePath;
                this.image.Visible = true;
                this.image.Texture = texture;
                isSetTexture = false;
                if(setNativeSize)
                    this.SetNativeSize();
                // if (this.bgRawAutoFit != null)
                // {
                //     this.bgRawAutoFit.SetTexture(texture);
                //     this.bgRawAutoFit.enabled = true;
                // }
            }
            if(!string.IsNullOrEmpty(baseTexturePath))
                ImageLoaderManager.Instance.ReleaseImage(baseTexturePath);
           
        }
        
        // /// <summary>
        // /// 设置网络图片地址（注意尽量不要和SetTexturePath混用
        // /// </summary>
        // /// <param name="url"></param>
        // /// <param name="defaultTexturePath"></param>
        // public async ETTask SetOnlineTexturePath(string url, string defaultTexturePath = null)
        // {
        //     this.ActivatingComponent();
        //     if (!string.IsNullOrEmpty(defaultTexturePath))
        //     {
        //         await SetTexturePath(defaultTexturePath);
        //     }
        //     version++;
        //     int thisVersion = version;
        //     var texture = await ImageLoaderManager.Instance.GetOnlineTexture(url);
        //     if (texture != null)
        //     {
        //         if (thisVersion != version)
        //         {
        //             ImageLoaderManager.Instance.ReleaseOnlineImage(url);
        //             return;
        //         }
        //         SetTexture(texture);
        //         if (!string.IsNullOrEmpty(cacheUrl))
        //         {
        //             ImageLoaderManager.Instance.ReleaseOnlineImage(cacheUrl);
        //             cacheUrl = null;
        //         }
        //         cacheUrl = url;
        //     }
        // }

        public string GetTexturePath()
        {
            return this.texturePath;
        }

        public void SetImageColor(Color color)
        {
            this.ActivatingComponent();
            this.image.Modulate = color;
        }
        public void SetImageAlpha(float a)
        {
            this.ActivatingComponent();
            this.image.Modulate = new Color(this.image.Modulate.R,this.image.Modulate.G,
                this.image.Modulate.B,a);
        }

        // public async ETTask SetImageGray(bool isGray)
        // {
        //     if (this.grayState == isGray) return;
        //     this.ActivatingComponent();
        //     this.grayState = isGray;
        //     Material mt = null;
        //     if (isGray)
        //     {
        //         mt = await MaterialManager.Instance.LoadMaterialAsync("UI/UICommon/Materials/uigray.mat");
        //         if (!this.grayState)
        //         {
        //             mt = null;
        //         }
        //     }
        //     this.image.Material = mt;
        // }
        public void SetTexture(Texture2D texture)
        {
            this.ActivatingComponent();
            this.image.Texture = texture;
            isSetTexture = true;
        }
        
        public void SetNativeSize()
        {
             this.ActivatingComponent();
             if (this.image.Texture != null)
             {
                 this.image.Size = this.image.Texture.GetSize();
             }
        }
                
        public Texture GetTexture()
        {
            ActivatingComponent();
            return this.image.Texture;
        }
        
        public void SetBase64(string data)
        {
            // 将Base64字符串转换为字节数组
            string base64Str = data;
           
            // 创建一个新的Texture2D对象
            if (base64texture == null) 
                base64texture = new Image(); // 初始大小无所谓，因为后面会重新加载
            // 加载图像数据
            var vs = base64Str.Split(";base64,");
            byte[] imageBytes = Convert.FromBase64String(base64Str);
            Error error = Error.Failed;
            if (vs[0].EndsWith("png"))
            {
                error = base64texture.LoadPngFromBuffer(imageBytes);
            }
            else if (vs[0].EndsWith("jpg"))
            {
                error = base64texture.LoadJpgFromBuffer(imageBytes);
            }
            else if (vs[0].EndsWith("bmp"))
            {
                error = base64texture.LoadBmpFromBuffer(imageBytes);
            }
            else if (vs[0].EndsWith("svg"))
            {
                error = base64texture.LoadSvgFromBuffer(imageBytes);
            }
            if (error != Error.Ok)
            {
                Log.Error("Failed to load image from Base64 string: " + error);
                return;
            }

            ImageTexture texture = ImageTexture.CreateFromImage(base64texture);
            SetTexture(texture);
        }

        private void ClearBase64()
        {
            if (base64texture != null)
            {
                base64texture.Free();
                base64texture = null;
            }
        }
    }
}
