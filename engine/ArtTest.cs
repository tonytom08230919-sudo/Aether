using Aether.Physics;
using Godot;
using System.Text.Json;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> ArtTest()
    {
        Pause();yield return 4;
        var source=W.Copy();var camera=View.Copy();
        Press(Key.F1);yield return 3;Click("helpPlates");yield return 4;
        CheckLayout("gallery");Still("01-gallery");
        AssertUi(_thumbnails.Count==6&&_thumbnails.Values.All(t=>t.GetWidth()==480&&t.GetHeight()==270),"six built-in preview exposures");
        Click("plate3");yield return 2;Click("styleOnly");yield return 4;
        AssertUi(View.Art.Enabled&&View.Art.Palette==2&&View.Span==camera.Span&&_page==Page.Studio,"borrow light and color only");
        Same([source],[W],"borrowing a design preserves all samples and bodies");
        Click("restoreVisual");yield return 3;
        AssertUi(JsonSerializer.Serialize(View)==JsonSerializer.Serialize(camera),"undo optical settings");
        Press(Key.F3);yield return 3;Click("plate1");yield return 3;Click("originArt");yield return 3;
        while(_modal=="busy")yield return 1;
        AssertUi(W.Time==0&&W.Bodies.Count==113&&_paused&&_page==Page.Studio,"open at first simulation sample");
        yield return 3;
        Click("artGallery");yield return 3;Click("plate0");yield return 3;Click("openArt");yield return 3;
        while(_modal=="busy")yield return 1;
        AssertUi(_sim.Scenario=="art-bloom"&&_paused&&W.Time>107&&W.Tracks[1].Points.Count>10000,"evolve the actual five trajectories");
        yield return 5;
        CheckLayout("art desk");Still("02-studio");
        var initial=W.Copy();camera=View.Copy();
        Click("colorBy");yield return 4;
        for(int i=0;i<7;i++){Click("mapping"+i);yield return 2;AssertUi(View.ColorBy==i,"color source "+i);}
        Click("mapping5");yield return 3;Click("palette2");yield return 2;
        Click("gainValue");yield return 3;Fill("1.35");yield return 3;
        Click("gradient0");yield return 2;Fill("#QXAFFF");yield return 2;
        AssertUi(_modal=="edit"&&_error!=""&&View.Art.Palette==2,"invalid sRGB rejected without altering palette");
        Fill("#3464DA");yield return 3;
        Click("gradient1");yield return 2;Fill("#38CBB3");yield return 2;
        Click("gradient2");yield return 2;Fill("#E0FFE3");yield return 4;
        AssertUi(View.Art.Gain==1.35&&View.Art.Palette==6&&View.Art.Middle=="38CBB3","user-defined three-stop gradient and gain");
        CheckLayout("custom palette");Still("03-palette");Click("applyPalette");yield return 3;
        for(int i=0;i<3;i++){
            Click("blend"+i);yield return 4;
            AssertUi(View.Art.Blend==i,"composite "+i);
        }
        Click("soloTrack");yield return 4;AssertUi(View.Art.Isolate,"single track");
        Click("soloTrack");yield return 3;Click("blend1");yield return 3;
        Click("studioPage1");yield return 3;
        Click("particleLightNumber");yield return 3;Fill("0");yield return 3;
        AssertUi(View.Art.ParticleLight==0&&View.ShowTracks&&W.Tracks[1].Points.Count>10000,
            "hiding passive markers preserves the integrated ribbons");
        Click("particleLightNumber");yield return 3;Fill("0.65");yield return 3;
        AssertUi(View.Art.ParticleLight==.65&&View.Art.Light==camera.Art.Light,"particle light is independent of stellar intensity");
        Click("bodyLightNumber");yield return 3;Fill("1.15");yield return 3;
        Click("orbitRateNumber");yield return 3;Fill("-0.12");yield return 3;
        Click("skyKind");yield return 3;
        CheckLayout("lights");Still("04-lights");
        AssertUi(View.Art.Light==1.15&&View.Art.OrbitRate==-.12&&View.Art.Sky==4,"lights, black sky and signed camera velocity");
        Click("watch");yield return 3;AssertUi(_hide&&_hits.Count==0,"clean camera");
        Still("05-custom");Press(Key.H);yield return 3;
        Click("restoreVisual");yield return 4;
        AssertUi(JsonSerializer.Serialize(View)==JsonSerializer.Serialize(camera),"restore original look after custom work");
        Click("studioPage2");yield return 4;CheckLayout("export");
        Click("advanceStill");yield return 3;Fill("0.5");yield return 3;
        Click("previewFrame");yield return 4;while(_modal=="busy")yield return 1;
        yield return 3;
        Click("frame1");yield return 3;while(_modal=="busy")yield return 1;
        yield return 3;Click("thirds");yield return 3;
        AssertUi(_modal=="frame"&&_previewEnd==initial.Time+.5,"time-sliced still preview reaches exact fixed step");
        CheckLayout("portrait preview");Still("06-framing");
        using(var thumbnail=_framePreview!.GetImage()){
            Click("saveFrame");yield return 3;
            while(_modal=="busy")yield return 1;
            using var original=Image.LoadFromFile(_exportName);
            AssertUi(original.GetWidth()==2160&&original.GetHeight()==3840,"4K portrait frame");
            File.Copy(_exportName,Path.Combine(_outputDir,"wallpaper.png"),true);
            original.Resize(thumbnail.GetWidth(),thumbnail.GetHeight(),Image.Interpolation.Lanczos);
            thumbnail.Convert(Image.Format.Rgb8);original.Convert(Image.Format.Rgb8);
            var small=thumbnail.GetData();var full=original.GetData();
            double mad=small.Zip(full,(p,q)=>Math.Abs(p-q)).Average();
            Evidence("crop",new{mad,w=thumbnail.GetWidth(),h=thumbnail.GetHeight(),initial=initial.Time,final=_previewEnd});
            AssertUi(mad<.3,"preview and final portrait agree in RGB");
        }
        Same([initial],[W],"forward exposure preserves the full experiment");
        AssertUi(_paused&&JsonSerializer.Serialize(View)==JsonSerializer.Serialize(camera),"preview did not move original camera");
        yield return 3;
        Click("advanceStill");yield return 3;Fill("200");yield return 3;
        string[] files=Directory.GetFiles(Exports);
        Click("still");yield return 1;Press(Key.Escape);yield return 4;
        AssertUi(_modal==""&&files.Order().SequenceEqual(Directory.GetFiles(Exports).Order()),"cancel long exposure without unfinished files");
        _seconds=3;_photoSize=2;
        Click("film");yield return 3;while(_film is {Count:<5})yield return 1;
        Press(Key.Escape);yield return 4;
        AssertUi(_modal==""&&File.Exists(_exportName)&&!Directory.EnumerateFiles(Exports,"*.part").Any(),"early stop finalizes a seekable recording");
        File.Copy(_exportName,Path.Combine(_outputDir,"early.avi"),true);
        Same([initial],[W],"early stop and cancel preserve all source state");
        _seconds=1;_photoSize=5;Click("filmLoop");yield return 3;
        Click("film");yield return 2;while(_modal=="busy")yield return 1;
        AssertUi(File.Exists(_exportName)&&!_atLimit&&W.Time==initial.Time,"orthographic camera loop exported at frozen time");
        File.Copy(_exportName,Path.Combine(_outputDir,"flat.avi"),true);
        yield return 3;Click("filmLoop");yield return 3;
        Click("studioPage0");yield return 3;Click("colorBy");yield return 3;Click("gradient1");yield return 3;Fill("#B56FC2");yield return 3;
        Click("applyPalette");yield return 3;
        Click("studioPage1");yield return 3;Click("particleLightNumber");yield return 3;Fill("0");yield return 3;
        Click("save");yield return 3;Fill("暮色 日冕花");yield return 3;
        while(_modal=="busy")yield return 1;
        var path=Directory.GetFiles(Saves,"暮色*.aether").Single();
        File.Copy(path,Path.Combine(_outputDir,"art.aether"),true);
        var saved=JsonSerializer.Serialize(View);
        Load(Presets.Make("haven"));ReadSaved(path);yield return 2;
        while(_modal=="busy")yield return 1;
        AssertUi(_page==Page.Studio&&JsonSerializer.Serialize(View)==saved&&View.Art.Middle=="B56FC2"&&
            View.Art.ParticleLight==0,"open artwork with complete editable style");
        Same([initial],[W],"art project preserves numerical state");
        _toast="";yield return 4;Still("07-restored");
    }
}
