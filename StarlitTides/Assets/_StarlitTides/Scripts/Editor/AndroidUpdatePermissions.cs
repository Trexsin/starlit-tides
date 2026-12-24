// AndroidUpdatePermissions: lets the Android build install its own updates (Online/Updater.cs), by
// adding two permissions to the manifest of every Android build. Google Play doesn't allow the first
// one for games: a Play version has to leave both out, and gets its updates from the store instead.

#if UNITY_EDITOR && UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace StarlitTides.EditorTools
{
    public class AndroidUpdatePermissions : IPostGenerateGradleAndroidProject
    {
        const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        public int callbackOrder { get { return 100; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(file);
            foreach (string name in new[] { "android.permission.REQUEST_INSTALL_PACKAGES", "android.permission.UPDATE_PACKAGES_WITHOUT_USER_ACTION" })
            {
                if (manifest.OuterXml.Contains(name)) continue;
                XmlElement permission = manifest.CreateElement("uses-permission");
                permission.SetAttribute("name", AndroidNamespace, name);
                manifest.DocumentElement.AppendChild(permission);
            }
            manifest.Save(file);
        }
    }
}
#endif
