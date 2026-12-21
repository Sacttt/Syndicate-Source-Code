using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using SyndicateLauncher;
using SyndicateLauncher.Models;
using SyndicateLauncher.Services;
using SyndicateLauncher.ViewModels;
internal static class Program
{
 [STAThread] static int Main(string[] args)
 {
  int checks=0;void Check(bool b,string text){if(!b)throw new Exception(text);checks++;}
  string temp=Path.Combine(Path.GetTempPath(),"SyndicateDifficultyUi-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
  var errors=new StringWriter();PresentationTraceSources.DataBindingSource.Listeners.Add(new TextWriterTraceListener(errors));PresentationTraceSources.DataBindingSource.Switch.Level=SourceLevels.Error;
  Check(GameLauncher.IsSupportedBuild("1.8.2"), "The Season 1 package accepts Fortnite 1.8.2.");
  Check(!GameLauncher.IsSupportedBuild("1.8") && !GameLauncher.IsSupportedBuild("10.40"),
   "The Season 1 package rejects other detected builds whose runtime modules are not packaged.");
  GameLauncher.ValidateBuild(new BuildInfo("1.8.2", 3741772, 1, DetectionSource.GameFiles, "FortniteClient-Win64-Shipping.exe"));
  bool wrongSeasonOneChangelistRejected = false;
  try { GameLauncher.ValidateBuild(new BuildInfo("1.8.2", 3741773, 1, DetectionSource.GameFiles, "FortniteClient-Win64-Shipping.exe")); }
  catch (InvalidOperationException) { wrongSeasonOneChangelistRejected = true; }
  Check(wrongSeasonOneChangelistRejected, "Season 1 package requires CL-3741772 exactly.");
  string tlsDirectory = LegacyXmppTrust.PrepareTlsFiles(Path.Combine(temp, "legacy-xmpp-tls"));
  using var tlsCertificate = X509Certificate2.CreateFromPemFile(
   Path.Combine(tlsDirectory, "cert.pem"), Path.Combine(tlsDirectory, "key.pem"));
  Check(tlsCertificate.HasPrivateKey, "Legacy XMPP TLS certificate has a matching private key.");
  Check(tlsCertificate.Export(X509ContentType.Cert).Length == LegacyXmppTrust.CertificateByteLength,
   "Legacy XMPP certificate matches the fixed-size Fortnite trust slot.");
  Check(tlsCertificate.GetNameInfo(X509NameType.DnsName, false) == "prod.ol.epicgames.com",
   "Legacy XMPP certificate names the expected loopback service.");
  var seasonOneModules = ModuleStartup.RequiredModulesFor("1.8.2");
  Check(seasonOneModules.SequenceEqual(new[] { "Erbium.dll", "cobalt.dll" }), "Season 1 requires only Erbium and Cobalt.");
  var seasonOneMenuModules = ModuleStartup.RequiredModulesFor("1.8.2", includeMenu: true);
  Check(seasonOneMenuModules.SequenceEqual(new[] { "Erbium.dll", "cobalt.dll", "SyndicateMenu.dll" }), "Season 1 menu is optional.");
  var seasonXModules = ModuleStartup.RequiredModulesFor("10.40");
  Check(seasonXModules.SequenceEqual(new[] { "Erbium.dll", "cobalt.dll", "console.dll", "SyndicateConsoleRecovery.dll" }), "10.40 requires its additional console modules.");

  string bundleRoot = Path.Combine(temp, "bundle-app");
  string bundleCache = Path.Combine(temp, "bundle-cache");
  Directory.CreateDirectory(bundleRoot);
  byte[] erbiumBytes = Encoding.UTF8.GetBytes("test-erbium-module");
  byte[] cobaltBytes = Encoding.UTF8.GetBytes("test-cobalt-module");
  var bundleManifest = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
  {
   ["Erbium.dll"] = Convert.ToHexString(SHA256.HashData(erbiumBytes)),
   ["cobalt.dll"] = Convert.ToHexString(SHA256.HashData(cobaltBytes))
  });
  using var bundleStream = new MemoryStream();
  using (var zip = new ZipArchive(bundleStream, ZipArchiveMode.Create, leaveOpen: true))
  {
   void AddEntry(string name, byte[] bytes)
   {
    var entry = zip.CreateEntry(name);
    using var output = entry.Open();
    output.Write(bytes);
   }
   AddEntry("dlls/manifest.json", bundleManifest);
   AddEntry("dlls/Erbium.dll", erbiumBytes);
   AddEntry("dlls/cobalt.dll", cobaltBytes);
  }
  byte[] bundleBytes = bundleStream.ToArray();
  string extracted = RuntimeBundle.Resolve(bundleRoot, bundleCache, () => new MemoryStream(bundleBytes));
  Check(File.Exists(Path.Combine(extracted, "dlls", "Erbium.dll")) && File.Exists(Path.Combine(extracted, "dlls", "cobalt.dll")),
   "A minimal Season 1 bundle extracts without unrelated 10.40 DLLs or LawinServer files.");

  var app=new App();app.InitializeComponent();
  try {
   var store=new SettingsService(temp);var library=new PresetStore(Path.Combine(temp,"Presets"));
   var vm=new MainViewModel(store,library);Check(vm.SkillSliders.Count==20&&vm.DifficultyPresets.Count==6,"Six built-ins and twenty controls.");
   for(int level=0;level<6;level++){vm.SetDifficultyCommand.Execute(level.ToString());Check(vm.DifficultyName==BotPreset.Levels[level]&&vm.DifficultyIndex==level,"Difficulty slider selects the corresponding built-in.");}
   Check(store.Load().BotPreset!.Mixed,"Mixed is saved.");
   vm.SkillSliders[0].Value=17;Check(vm.DifficultyName=="Custom"&&!store.Load().BotPreset!.Mixed,"Mixed slider edit becomes a fixed custom preset.");
   Check(vm.SkillSliders[0].Value==17&&vm.SkillSliders[1].Value==50,"Independent slider change.");
   vm.PresetName="Shared profile";vm.SavePresetCommand.Execute(null);Check(vm.DifficultyName=="Shared profile"&&library.Load().Single().Values["aimAccuracy"]==17,"Save preset command.");
   var restored=new MainViewModel(store,library);Check(restored.SkillSliders[0].Value==17&&restored.DifficultyName=="Shared profile","Custom settings survive restart.");
   restored.SetDifficultyCommand.Execute("4");restored=new MainViewModel(store,library);Check(restored.DifficultyIndex==4&&restored.DifficultyName=="Sweat","Built-in slider position survives restart.");
   restored.DifficultyIndex=5;Check(store.Load().BotPreset!.Mixed,"Slider chooses Mixed.");
   restored.DifficultyIndex=2;restored.IsSettingsOpen=true;
   var window=new MainWindow(restored);var root=(FrameworkElement)window.Content;
   root.Measure(new Size(996,576));root.Arrange(new Rect(0,0,996,576));root.UpdateLayout();
   foreach(var e in Descendants(root).OfType<FrameworkElement>()){e.BeginAnimation(UIElement.OpacityProperty,null);if(e.RenderTransform is TranslateTransform t)t.BeginAnimation(TranslateTransform.XProperty,null);}
   // The Match & Bots page is hidden when another settings tab is active.
   // Resolve it by its stable XAML name instead of assuming hidden descendants
   // are present in the root visual tree during an offscreen test.
   var matchPage=window.FindName("SettingsPageMatch") as FrameworkElement
       ?? throw new InvalidOperationException("The Match & Bots settings page was not created.");
   matchPage.Visibility=Visibility.Visible;
   matchPage.ApplyTemplate();root.UpdateLayout();matchPage.UpdateLayout();
   Check(Descendants(matchPage).OfType<TextBlock>().Any(t=>t.Text=="Difficulty"),
       "The Match & Bots page contains its difficulty section.");
   Directory.CreateDirectory(args[0]);Render(matchPage,Path.Combine(args[0],"ui-difficulty.png"));
   var expander=Descendants(matchPage).OfType<Expander>().Single();expander.IsExpanded=true;root.UpdateLayout();
   var items=Descendants(expander).OfType<ItemsControl>().First();items.Measure(new Size(450,double.PositiveInfinity));items.Arrange(new Rect(new Point(),items.DesiredSize));items.UpdateLayout();
   Check(Descendants(items).OfType<Slider>().Count()==20,"All twenty visible sliders have WPF templates.");
   Render(items,Path.Combine(args[0],"ui-all-skills.png"));
   Check(errors.ToString().Length==0,"WPF binding errors: "+errors);
   Console.WriteLine($"PASS: {checks} WPF difficulty, persistence, preset-command and offscreen rendering checks; no window shown or game launched.");
   window.Close();return 0;
  }finally{app.Shutdown();Directory.Delete(temp,true);}
 }
 static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
 {
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var next in Descendants(child))yield return next;}
 }
 static T? FindAncestor<T>(DependencyObject element) where T : DependencyObject
 {
  var current=VisualTreeHelper.GetParent(element);
  while(current is not null){if(current is T match)return match;current=VisualTreeHelper.GetParent(current);}
  return null;
 }
 static void Render(FrameworkElement e,string path)
 {
  int width=(int)Math.Ceiling(e.ActualWidth),height=(int)Math.Ceiling(e.ActualHeight);
  var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(e);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(path);encoder.Save(file);
 }
}

