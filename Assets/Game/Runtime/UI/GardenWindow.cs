using System;
using UnityEngine;
using UnityEngine.UI;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    public abstract class GardenWindow : MonoBehaviour
    {
        protected Font font;
        protected static readonly Color32 Cream = Hex(0xFFF2CD), Honey = Hex(0xFFCA47), Ink = Hex(0x53341E),
            Pine = Hex(0x244D38), Green = Hex(0x8ED14A), Toast = Hex(0xF2D899);
        protected static Color32 Hex(int rgb) => new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        protected static (RectTransform parent,float top) ScrollList(RectTransform parent,int count,int visible,
            float width,float step,float firstY,ref RectTransform seedContent,int index=-1)
        {
            float offset=seedContent ? seedContent.anchoredPosition.y : 0;
            seedContent=null;
            if (count<=visible) return (parent,firstY);
            float height=visible*step;
            var root=Node(parent,"Scroll",0,firstY-(visible-1)*step/2,width+16,height);
            var view=Node(root,"Viewport",-8,0,width,height);
            view.gameObject.AddComponent<Image>().color=Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            seedContent=Node(view,"Content",0,0,width,count*step);
            seedContent.anchorMin=seedContent.anchorMax=seedContent.pivot=new Vector2(.5f,1);
            if (index>=0)
                offset=Mathf.Clamp(offset,(index-visible+1)*step,index*step);
            seedContent.anchoredPosition=Vector2.up*Mathf.Clamp(offset,0,(count-visible)*step);

            var track=Box(root,"Track",width/2+3,0,10,height,Toast,5,Shape.Flat,true);
            var handle=Box(track,"Handle",0,0,0,0,Pine,5,Shape.Flat,true);
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.navigation=new Navigation {mode=Navigation.Mode.None};
            bar.targetGraphic=handle.GetComponent<GardenGraphic>();
            bar.handleRect=handle;
            bar.direction=Scrollbar.Direction.BottomToTop;
            var scroll=root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;
            scroll.content=seedContent;
            scroll.verticalScrollbar=bar;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=step/6;
            return (seedContent,(count-1)*step/2);
        }

        protected static void Remove(RectTransform rect)
        {
            if (!rect) return;
            rect.gameObject.SetActive(false);
            Destroy(rect.gameObject);
        }

        protected static RectTransform Node(Transform parent,string name,float x,float y,float width,float height)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,height);
            return rect;
        }

        protected static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color32 tint,
            float radius=18,Shape shape=Shape.Panel,bool hit=false)
        {
            var rect = Node(parent,name,x,y,w,h);
            var art = rect.gameObject.AddComponent<GardenGraphic>();
            art.shape=shape;
            art.color=tint;
            art.radius=radius;
            art.raycastTarget=hit;
            return rect;
        }

        protected static RectTransform Icon(Transform parent,Shape shape,float x,float y,float size) =>
            Box(parent,shape.ToString(),x,y,size,size,Color.white,0,shape);

        protected static GardenGraphic LeagueBadge(Transform parent, int icon, float x, float y, float size)
        {
            var badge = Icon(parent, Shape.League, x, y, size).GetComponent<GardenGraphic>();
            badge.variant = icon;
            return badge;
        }

        protected static RectTransform Produce(Transform parent,Variety plant,float x,float y,float size)
        {
            var icon = Produce(parent,plant.Crop,x,y,size,plant.IsGolden);
            Badge.AddRing(icon,plant);
            return icon;
        }

        protected static RectTransform Produce(Transform parent,CropType crop,float x,float y,float size,bool golden=false)
        {
            if (crop.Art == null)
            {
                var icon = Icon(parent,crop.Icon==ProduceIcon.Cabbage ? Shape.Cabbage : Shape.Carrot,x,y,size);
                icon.GetComponent<GardenGraphic>().golden = golden;
                return icon;
            }
            var rect = Node(parent, crop.Icon.ToString(), x, y, size, size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = crop.Art.poses;
            image.uvRect = CropArt.Frame(golden ? CropArt.Gold : 0);
            image.raycastTarget = false;
            return rect;
        }

        protected Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color32 tint,
            TextAnchor align=TextAnchor.MiddleCenter)
        {
            var node = Node(parent,"Label",x,y,w,h);
            node.gameObject.AddComponent<CanvasRenderer>();
            var label = node.gameObject.AddComponent<Text>();
            label.raycastTarget=false;
            label.font=font;
            label.fontStyle=FontStyle.Bold;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=11;
            label.resizeTextMaxSize=label.fontSize=size;
            label.alignment=align;
            label.color=tint;
            label.text=value;
            return label;
        }

        protected static void Listen(RectTransform rect,Action onClick)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.navigation = new Navigation {mode=Navigation.Mode.None};
            button.targetGraphic = rect.GetComponent<GardenGraphic>();
            button.onClick.AddListener(()=>onClick());
        }

        protected RectTransform ActionButton(Transform parent,string name,string text,float x,float y,float w,float h,
            Color32 tint,Action action,bool enabled=true)
        {
            var rect=Box(parent,name,x,y,w,h,enabled ? tint : Hex(0xD6C6A7),Mathf.Min(28,h/2),Shape.Panel,true);
            Listen(rect,action);
            rect.GetComponent<Button>().interactable=enabled;
            Label(rect,text,0,1,w-14,h-8,h>55 ? 23 : 19,Ink);
            return rect;
        }
    }
}
