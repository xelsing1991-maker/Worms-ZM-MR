#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace RoomBattle
{
    internal static class CatSaveUpgrade
    {
        const string Library="advapi32.dll";
        [DllImport(Library,CharSet=CharSet.Unicode)]
        static extern int RegOpenKeyEx(IntPtr root,string path,int options,int rights,out IntPtr key);
        [DllImport(Library,CharSet=CharSet.Unicode)]
        static extern int RegCreateKeyEx(IntPtr root,string path,int reserved,IntPtr cls,int options,int rights,IntPtr attrs,out IntPtr key,IntPtr disposition);
        [DllImport(Library,CharSet=CharSet.Unicode)]
        static extern int RegEnumValue(IntPtr key,int index,StringBuilder name,ref int length,IntPtr reserved,out int kind,byte[] buffer,ref int bytes);
        [DllImport(Library,CharSet=CharSet.Unicode)]
        static extern int RegQueryValueEx(IntPtr key,string name,IntPtr reserved,IntPtr kind,IntPtr data,ref int length);
        [DllImport(Library,CharSet=CharSet.Unicode)]
        static extern int RegSetValueEx(IntPtr key,string name,int reserved,int kind,byte[] data,int length);
        [DllImport(Library)] static extern int RegCloseKey(IntPtr key);

        // Профиль .NET Standard в Unity не содержит Microsoft.Win32.Registry.
        static void TransferSettings(string src,string dest)
        {
            var user=new IntPtr(unchecked((int)0x80000001));
            int result=RegOpenKeyEx(user,src,0,1,out var old);
            if(result==2) return;
            if(result!=0) throw new IOException("Открытие параметров "+result);
            IntPtr next=IntPtr.Zero;
            try
            {
                result=RegCreateKeyEx(user,dest,0,IntPtr.Zero,0,3,IntPtr.Zero,out next,IntPtr.Zero);
                if(result!=0) throw new IOException("Запись параметров "+result);
                var name=new StringBuilder(512);
                var buffer=new byte[1048576];
                for(int i=0;;i++)
                {
                    int n=name.Capacity,bytes=buffer.Length;
                    result=RegEnumValue(old,i,name,ref n,IntPtr.Zero,out var kind,buffer,ref bytes);
                    if(result==259) break;
                    if(result!=0) throw new IOException("Чтение параметров "+result);
                    string k=name.ToString();
                    if(!k.StartsWith("RoomBattle.",StringComparison.Ordinal)) continue;
                    int count=0;
                    if(RegQueryValueEx(next,k,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,ref count)!=2) continue;
                    result=RegSetValueEx(next,k,0,kind,buffer,bytes);
                    if(result!=0) throw new IOException("Перенос параметров "+result);
                }
            }
            finally
            {
                if(next!=IntPtr.Zero) RegCloseKey(next);
                RegCloseKey(old);
            }
        }

        // Старую папку не изменяем. Повторный запуск никогда не перезаписывает новые данные.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Upgrade()
        {
            if(Application.isBatchMode || PlayerPrefs.HasKey("Cats.Migrated")) return;
            try
            {
                string dest=Application.persistentDataPath;
                const string oldName="Room Battle MR";
                var old=Path.Combine(Directory.GetParent(dest).FullName,oldName);
                Directory.CreateDirectory(dest);
                foreach(var leaf in new[]{"career.json","career.json.bak","map.json","map.json.bak"})
                {
                    var path=Path.Combine(old,leaf);
                    var to=Path.Combine(dest,leaf);
                    if(File.Exists(path) && !File.Exists(to)) File.Copy(path,to);
                }
                TransferSettings(@"Software\LocalMR\"+oldName,@"Software\LocalMR\"+Application.productName);
                PlayerPrefs.SetInt("Cats.Migrated",1);
                PlayerPrefs.Save();
            }
            catch(Exception e) { Debug.LogWarning("Перенос сохранений · "+e.Message); }
        }
    }
}
#endif
