using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NiniUI.Reviews;
using UnityEngine;

namespace MeowKitchen
{
    internal sealed class MailboxPhotoStore : IDisposable
    {
        readonly Func<string> slotDirectory;
        readonly string photoDirectory;
        readonly List<Sprite> thumbnails=new List<Sprite>();
        Sprite cover;
        string loadedCover;
        internal MailboxPhotoStore(Func<string> slotDirectory,string photoDirectory){this.slotDirectory=slotDirectory;this.photoDirectory=photoDirectory;}
        string ResolveOwned(string relative)
        {
            if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||!relative.Replace('\\','/').StartsWith("ShopCovers/",StringComparison.Ordinal))throw new InvalidDataException("店照路径无效。");
            string root=Path.GetFullPath(slotDirectory()),full=Path.GetFullPath(Path.Combine(root,relative));
            if(!full.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("店照路径超出当前档案。");
            return full;
        }
        string ResolveSource(string id)
        {
            if(string.IsNullOrEmpty(id)||Path.GetFileName(id)!=id)throw new InvalidDataException("照片编号无效。");
            string extension=Path.GetExtension(id).ToLowerInvariant();if(extension!=".jpg"&&extension!=".png")throw new InvalidDataException("照片格式无效。");
            return Path.Combine(photoDirectory,id);
        }
        static Sprite Load(string path)
        {
            Texture2D texture=null;
            try
            {
                byte[] bytes=File.ReadAllBytes(path);if(bytes.Length==0||bytes.Length>32*1024*1024)return null;
                bool jpg=bytes.Length>100&&bytes[0]==255&&bytes[1]==216&&bytes[2]==255;
                bool png=bytes.Length>24&&bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71;
                if(!jpg&&!png)return null;
                texture=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!texture.LoadImage(bytes)||texture.width<1||texture.height<1||texture.width>8192||texture.height>8192){UnityEngine.Object.Destroy(texture);return null;}
                texture.name=Path.GetFileName(path);texture.wrapMode=TextureWrapMode.Clamp;
                return Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),Vector2.one*.5f,100);
            }
            catch{if(texture)UnityEngine.Object.Destroy(texture);return null;}
        }
        static void Release(Sprite sprite){if(!sprite)return;var texture=sprite.texture;UnityEngine.Object.Destroy(sprite);if(texture)UnityEngine.Object.Destroy(texture);}
        internal List<SavedPhoto> ListPhotos()
        {
            ReleaseOptions();var result=new List<SavedPhoto>();
            if(!Directory.Exists(photoDirectory))return result;
            foreach(string path in Directory.GetFiles(photoDirectory).Where(p=>new[]{".jpg",".png"}.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderByDescending(Path.GetFileName,StringComparer.Ordinal))
            {
                var sprite=Load(path);if(sprite)thumbnails.Add(sprite);
                result.Add(new SavedPhoto{id=Path.GetFileName(path),label=Path.GetFileNameWithoutExtension(path),preview=sprite,available=sprite!=null});
            }
            return result;
        }
        internal Sprite Cover(string key)
        {
            if(key==ShopProfile.DefaultCoverKey||string.IsNullOrEmpty(key)){ReleaseCover();return null;}
            string path;
            try{path=ResolveOwned(key);}catch{ReleaseCover();return null;}
            if(loadedCover==path&&cover&&File.Exists(path))return cover;
            ReleaseCover();loadedCover=path;cover=Load(path);return cover;
        }
        internal bool PrepareCover(string sourceId,string runId,out string relative,out Sprite sprite,out string reason)
        {
            relative=null;sprite=null;reason="照片不可用，现有店照已保留。";
            try
            {
                string source=ResolveSource(sourceId);
                if(!File.Exists(source))return false;
                var probe=Load(source);if(!probe)return false;Release(probe);
                relative="ShopCovers/"+runId+"/"+Guid.NewGuid().ToString("N")+Path.GetExtension(source).ToLowerInvariant();
                string destination=ResolveOwned(relative);Directory.CreateDirectory(Path.GetDirectoryName(destination));string pending=destination+".tmp";
                using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){input.CopyTo(output);output.Flush(true);}
                File.Move(pending,destination);sprite=Load(destination);
                if(!sprite){Discard(relative,null);relative=null;return false;}
                reason="";return true;
            }
            catch(Exception error){if(relative!=null)Discard(relative,sprite);relative=null;sprite=null;reason="店照保存失败，现有店照已保留。 "+error.Message;return false;}
        }
        internal void AcceptCover(string relative,Sprite sprite){ReleaseCover();cover=sprite;loadedCover=ResolveOwned(relative);}
        internal void Discard(string relative,Sprite sprite)
        {
            Release(sprite);
            try{string path=ResolveOwned(relative);if(File.Exists(path))File.Delete(path);if(File.Exists(path+".tmp"))File.Delete(path+".tmp");}catch{}
        }
        internal void ReleaseOptions(){foreach(var sprite in thumbnails)Release(sprite);thumbnails.Clear();}
        void ReleaseCover(){Release(cover);cover=null;loadedCover=null;}
        public void Dispose(){ReleaseOptions();ReleaseCover();}
    }
}
