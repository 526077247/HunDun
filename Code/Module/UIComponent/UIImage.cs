// using System;
// using System.Collections.Generic;
// using System.Linq;
// using System.Text;
// using System.Threading.Tasks;
// using Godot;
//
// namespace HunDun
// {
//     public class UIImage:UIBaseContainer,IOnCreate<string>,IOnDestroy
//     {
//         string spritePath;
//         TextureRect image;
//         // BgAutoFit bgAutoFit;
//         bool grayState;
//         private bool isSetSprite;
//         private int version = 0;
//         private string cacheUrl;
//         #region override
//
//         public void OnCreate(string path)
//         {
//             SetSpritePath(path).Coroutine();
//         }
//
//         public void OnDestroy()
//         {
//             if (!string.IsNullOrEmpty(spritePath))
//             {
//                 this.image.Texture = null;
//                 ImageLoaderManager.Instance?.ReleaseImage(spritePath);
//                 spritePath = null;
//             }
//
//             if (isSetSprite)
//             {
//                 this.image.Texture = null;
//                 isSetSprite = false;
//             }
//             
//             if (!string.IsNullOrEmpty(cacheUrl))
//             {
//                 ImageLoaderManager.Instance?.ReleaseOnlineImage(cacheUrl);
//             }
//         }
//
//         #endregion
//         
//         void ActivatingComponent()
//         {
//             if (this.image == null)
//             {
//                 this.image = this.GetTransform()  as TextureRect;
//                 if (this.image == null)
//                 {
//                     Log.Error($"添加UI侧组件UIImage时，物体{this.GetTransform().Name}不是TextureRect组件");
//                 }
//                 // this.bgAutoFit =  this.GetGameObject().GetComponent<BgAutoFit>();
//             }
//         }
//         /// <summary>
//         /// 设置图片地址（注意尽量不要和SetOnlineSpritePath混用
//         /// </summary>
//         /// <param name="spritePath"></param>
//         /// <param name="setNativeSize"></param>
//         /// <param name="callback"></param>
//         public async ETTask SetSpritePath(string spritePath,bool setNativeSize = false,Action callback = null)
//         {
//             version++;
//             int thisVersion = version;
//             if (spritePath == this.spritePath && !isSetSprite)
//             {
//                 if (image != null) this.image.enabled = true;
//                 callback?.Invoke();
//                 return;
//             }
//             this.ActivatingComponent();
//             // if (this.bgAutoFit != null) this.bgAutoFit.enabled = false;
//             this.image.enabled = false;
//             var baseSpritePath = this.spritePath;
//
//             if (string.IsNullOrEmpty(spritePath))
//             {
//                 this.image.sprite = null;
//                 this.image.enabled = true;
//                 isSetSprite = false;
//                 this.spritePath = spritePath;
//             }
//             else
//             {
//                 var sprite = await ImageLoaderManager.Instance.LoadSpriteAsync(spritePath);
//                 if (thisVersion != version)
//                 {
//                     ImageLoaderManager.Instance.ReleaseImage(spritePath);
//                     callback?.Invoke();
//                     return;
//                 }
//                 this.spritePath = spritePath;
//                 // this.image.enabled = true;
//                 this.image.Texture = sprite;
//                 isSetSprite = false;
//                 if(setNativeSize)
//                     this.SetNativeSize();
//                 if (this.bgAutoFit != null)
//                 {
//                     this.bgAutoFit.SetSprite(sprite);
//                     this.bgAutoFit.enabled = true;
//                 }
//             }
//             if(!string.IsNullOrEmpty(baseSpritePath))
//                 ImageLoaderManager.Instance.ReleaseImage(baseSpritePath);
//            
//             callback?.Invoke();
//         }
//
//         /// <summary>
//         /// 设置网络图片地址（注意尽量不要和SetSpritePath混用
//         /// </summary>
//         /// <param name="url"></param>
//         /// <param name="setNativeSize"></param>
//         /// <param name="defaultSpritePath"></param>
//         public async ETTask SetOnlineSpritePath(string url, bool setNativeSize = false, string defaultSpritePath = null)
//         {
//             this.ActivatingComponent();
//             if (!string.IsNullOrEmpty(defaultSpritePath))
//             {
//                 await SetSpritePath(defaultSpritePath,setNativeSize);
//             }
//             version++;
//             int thisVersion = version;
//             var sprite = await ImageLoaderManager.Instance.GetOnlineSprite(url);
//             if (sprite != null)
//             {
//                 if (thisVersion != version)
//                 {
//                     ImageLoaderManager.Instance.ReleaseOnlineImage(url);
//                     return;
//                 }
//                 SetSprite(sprite);
//                 if (!string.IsNullOrEmpty(cacheUrl))
//                 {
//                     ImageLoaderManager.Instance.ReleaseOnlineImage(cacheUrl);
//                     cacheUrl = null;
//                 }
//                 cacheUrl = url;
//             }
//         }
//
//         public void SetNativeSize()
//         {
//             this.ActivatingComponent();
//             if (this.image.Texture != null)
//             {
//                 this.image.Size = this.image.Texture.GetSize();
//             }
//         }
//
//         public string GetSpritePath()
//         {
//             return this.spritePath;
//         }
//         public void SetColor(string colorStr)
//         {
//             if(string.IsNullOrEmpty(colorStr)) return;
//             if (!colorStr.StartsWith("#")) colorStr = "#" + colorStr;
//             if (Color.HtmlIsValid(colorStr))
//             {
//                 this.ActivatingComponent();
//                 this.image.Modulate = new Color(colorStr);
//             }
//             else
//             {
//                 Log.Error("Set image color error, color is "+colorStr);
//             }
//         }
//         public void SetColor(Color color)
//         {
//             this.ActivatingComponent();
//             this.image.Modulate = color;
//         }
//
//         public Color GetColor()
//         {
//             this.ActivatingComponent();
//             return this.image.Modulate;
//         }
//         public void SetImageAlpha(float a,bool changeChild=false)
//         {
//             this.ActivatingComponent();
//             this.image.Modulate = new Color(this.image.Modulate.R,this.image.Modulate.G,
//                 this.image.Modulate.B,a);
//             if (changeChild)
//             {
//                 var images = this.image.GetChildren(true);;
//                 for (int i = 0; i < images.Count; i++)
//                 {
//                     if (images[i] is TextureRect textureRect)
//                     {
//                         textureRect.Modulate = new Color(textureRect.Modulate.R,textureRect.Modulate.G,textureRect.Modulate.B,a);
//                     }
//                     
//                 }
//                 // var texts = this.unity_uiimage.GetComponentsInChildren<TMPro.TMP_Text>(false);
//                 // for (int i = 0; i < texts.Length; i++)
//                 // {
//                 //     texts[i].color = new Color(texts[i].color.r,texts[i].color.g, texts[i].color.b,a);
//                 // }
//             }
//         }
//
//         // public async ETTask SetImageGray(bool isGray)
//         // {
//         //     if (this.grayState == isGray) return;
//         //     this.ActivatingComponent();
//         //     this.grayState = isGray;
//         //     Material mt = null;
//         //     if (isGray)
//         //     {
//         //         mt = await MaterialManager.Instance.LoadMaterialAsync("UI/UICommon/Materials/uigray.mat");
//         //         if (!this.grayState)
//         //         {
//         //             mt = null;
//         //         }
//         //     }
//         //     this.image.Material = mt;
//         // }
//         
//
//         public Material GetMaterial()
//         {
//             this.ActivatingComponent();
//             return this.image.Material;
//         }
//
//         public void SetSprite(Texture2D sprite)
//         {
//             this.ActivatingComponent();
//             this.image.Texture = sprite;
//             isSetSprite = true;
//         }
//     }
// }
