#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

namespace PortalShift
{
    sealed class QuestHandManifest : IPostGenerateGradleAndroidProject
    {
        // XR Hands declares hand tracking optional at order 10. The game requires it.
        public int callbackOrder => 20;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            XNamespace android = "http://schemas.android.com/apk/res/android";
            var document = XDocument.Load(manifest, LoadOptions.PreserveWhitespace);
            var hands = document.Root.Elements("uses-feature").SingleOrDefault(element =>
                (string)element.Attribute(android + "name") == "oculus.software.handtracking");
            if (hands == null)
                throw new BuildFailedException("XR Hands did not declare hand tracking in the Quest manifest.");
            hands.SetAttributeValue(android + "required", "true");
            document.Save(manifest, SaveOptions.DisableFormatting);
        }
    }
}
#endif
