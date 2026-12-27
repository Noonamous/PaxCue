using System.IO;
using Studio.Core;
namespace PresenterStudio;
public static class ServicePlannerTests{
 static bool Refused<T>(Action a) where T:Exception{try{a();return false;}catch(T){return true;}}
 public static Presentation Song(string title,string ccli,string author,params string[] groups){
  var cues=groups.Select(g=>new Cue(Guid.NewGuid(),g,Scene.Text(title+" "+g.ToLowerInvariant()+" words"),[])).ToArray();
  return new(Guid.NewGuid(),title,cues,groups.Select((g,i)=>new Group(Guid.NewGuid(),g,"#3972BD",[cues[i].Id])).ToArray(),[],new SongMetadata(Author:author,Ccli:ccli,Key:"G"));
 }
 public static void Run(Action<bool,string> need){
  var pasted=SongText.Build(" Paste test ","[Verse 1]\n[G]Morning light\nEvening [D]song\nThird line\n\nChorus:\nSing it out\n\nVerse 2\nSecond words\n\nChorus\n",2,new SongMetadata(Key:"G"));
  need(pasted.Title=="Paste test"&&pasted.Groups.Select(g=>g.Name).SequenceEqual(["Verse 1","Chorus","Verse 2"])&&pasted.Groups[0].CueIds.Length==2&&pasted.Arrangements.Single().GroupIds.SequenceEqual([pasted.Groups[0].Id,pasted.Groups[1].Id,pasted.Groups[2].Id,pasted.Groups[1].Id])&&pasted.Cues[0].Visual.Elements[0].Value=="Morning light\nEvening song"&&pasted.Cues[0].Visual.Elements[0].Chords!.Length==2,"pasted lyrics keep parts, repeats and chords");
  need(SongText.Build("Plain","One\nTwo\n\nThree").Groups.Select(g=>g.Name).SequenceEqual(["Verse 1","Verse 2"])&&SongText.Build("Empty","").Cues.Length==1,"pasted lyrics without headings");
  var chordMarks=new[]{new ChordMark(0,1,"G"),new ChordMark(8,9,"D")};var kept2=ChordSong.Remap("Morning light","Mornings light",chordMarks);need(kept2!.Length==2&&kept2[0].Start==0&&kept2[1].Start==9&&ChordSong.Remap("Morning light","Evening light",chordMarks)!.Single().Label=="D","editing words keeps the other chords");
  var began=DateTimeOffset.UnixEpoch;Guid itemA=Guid.NewGuid(),itemB=Guid.NewGuid();var paced=new RehearsalClock(began);paced.Observe(itemA,began.AddSeconds(5));paced.Observe(itemA,began.AddSeconds(20));paced.Observe(itemB,began.AddSeconds(35));paced.Observe(itemA,began.AddSeconds(45));var lasted=paced.Measure(began.AddSeconds(50));need(lasted[itemA]==35&&lasted[itemB]==10&&lasted.Count==2,"rehearsal clock adds repeated visits");
  var demo=Workspace.Demo();var grace=Song("Grace","1001","A. Smith","Verse 1","Chorus","Verse 2","Bridge");var other=Song("Grace","2002","B. Jones","Verse 1","Chorus");var talk=Song("Message","","","Title");
  var d=demo with{Library=[..demo.Library,grace,other,talk]};var template=ServicePlanner.SundayTemplate();
  need(template.Template&&template.Entries.Length==0&&template.Sections!.Select(s=>s.Name).SequenceEqual(["Welcome","Worship","Sermon","Response","Closing"]),"reusable Sunday template sections");
  template=ServicePlanner.Insert(template,[grace],2);template=ServicePlanner.Insert(template,[talk],4);
  need(ServicePlanner.Lines(template).Select(l=>l.Header?.Name??d.Library.Single(p=>p.Id==l.Entry!.PresentationId).Title).SequenceEqual(["Welcome","Worship","Grace","Sermon","Message","Response","Closing"]),"entries land under the intended header, empty headers retained");
  d=ServicePlanner.WithPlaylist(d,template);d.Validate();need(Rundown.Expand(d,template).Length==5,"section headers are not takeable cues");
  var a=ServicePlanner.Instantiate(d,template,"Morning");var b=ServicePlanner.Instantiate(d,template,"Evening");d=ServicePlanner.WithPlaylist(ServicePlanner.WithPlaylist(d,a),b);d.Validate();
  var ids=new[]{template,a,b}.SelectMany(p=>p.Entries.Select(e=>e.Id).Concat(p.Sections!.Select(s=>s.Id)).Append(p.Id)).ToArray();
  need(ids.Distinct().Count()==ids.Length&&!a.Template&&a.Entries.Select(e=>e.PresentationId).SequenceEqual(template.Entries.Select(e=>e.PresentationId)),"two services have independent playlist, section and entry identities and shared library songs");
  var graceEntry=a.Entries[0].Id;var d2=ServicePlanner.RepeatGroup(d,a.Id,graceEntry,1);d2.Validate();var a2=d2.Playlists.Single(p=>p.Id==a.Id);
  need(Rundown.Expand(d2,a2).Select(o=>o.Section).SequenceEqual(["Verse 1","Chorus","Chorus","Verse 2","Bridge","Title"]),"chorus repeats in exact order");
  need(Rundown.Expand(d2,d2.Playlists.Single(p=>p.Id==b.Id)).Select(o=>o.Section).SequenceEqual(["Verse 1","Chorus","Verse 2","Bridge","Title"])&&d2.Playlists.Single(p=>p.Id==template.Id)==template,"repeating a chorus in one service leaves the other service and template alone");
  var d3=ServicePlanner.RepeatGroup(d2,a.Id,graceEntry,4);need(d3.Library.Single(p=>p.Id==grace.Id).Arrangements.Length==1&&d3.Playlists.Single(p=>p.Id==a.Id).Entries[0].ArrangementId==a2.Entries[0].ArrangementId,"further edits reuse the service's own arrangement");
  var (dup,made)=ServicePlanner.Duplicate(a2,[a2.Entries[0].Id,a2.Entries[1].Id]);
  need(made.Length==2&&dup.Entries.Length==4&&dup.Entries.Select(e=>e.Id).Distinct().Count()==4&&dup.Entries[2].ArrangementId==a2.Entries[0].ArrangementId,"multi-entry duplicate keeps arrangements with fresh IDs");
  var moved=ServicePlanner.Move(dup,made,1);
  need(moved.Entries.Select(e=>e.Id).SequenceEqual([made[0],made[1],a2.Entries[0].Id,a2.Entries[1].Id])&&moved.Entries[0].Section==moved.Sections![0].Id&&moved.Entries[2].Section==moved.Sections[1].Id,"selected entries move together into the target section in order");
  var worship=moved.Sections![1].Id;var block=ServicePlanner.Move(moved,[worship],ServicePlanner.Lines(moved).Length);
  need(block.Sections![^1].Id==worship&&block.Entries[^1].Id==a2.Entries[0].Id&&block.Entries.Length==4,"moving a header carries its entries");
  var trimmed=ServicePlanner.Remove(moved,[worship]);need(trimmed.Entries.Length==4&&trimmed.Sections!.Length==4&&trimmed.Entries.Single(e=>e.Id==a2.Entries[0].Id).Section==moved.Sections[0].Id,"removing a header keeps its entries");
  var nudged=ServicePlanner.Nudge(moved,[made[1]],1);need(nudged.Entries.Single(e=>e.Id==made[1]).Section==worship&&nudged.Entries.Select(e=>e.Id).SequenceEqual(moved.Entries.Select(e=>e.Id)),"keyboard move steps across a header");
  need(ServicePlanner.Nudge(moved,[moved.Sections[0].Id],-1)==moved&&ServicePlanner.Lines(ServicePlanner.Nudge(moved,[worship],-1))[0].Id==worship,"whole section steps over its neighbour and stops at the edge");
  // Older editors append entries without a section. Nothing may vanish or reorder.
  var legacy=moved with{Entries=[..moved.Entries,new(Guid.NewGuid(),talk.Id)]};var normal=ServicePlanner.FromLines(legacy,ServicePlanner.Lines(legacy));need(normal.Entries.Select(e=>e.Id).SequenceEqual(legacy.Entries.Select(e=>e.Id))&&normal.Sections!.SequenceEqual(moved.Sections!),"entries from an older editor stay visible in order");
  need(Refused<InvalidDataException>(()=>(d with{Playlists=[a with{Entries=[a.Entries[0] with{Section=Guid.NewGuid()}]}]}).Validate())&&Refused<InvalidDataException>(()=>(d with{Playlists=[a with{StartsAt="25:99"}]}).Validate())&&Refused<InvalidDataException>(()=>(d with{Playlists=[a with{Sections=[new(Guid.NewGuid(),"X","red")]}]}).Validate()),"invalid section, time and color rejected");
  need(Refused<InvalidOperationException>(()=>ServicePlanner.Move(a with{SmartQuery="x"},[graceEntry],0)),"smart playlists must be frozen first");
  // Live output and automation while the plan changes underneath it.
  var line=Rundown.Expand(d3,d3.Playlists.Single(p=>p.Id==a.Id));var chorus2=line[2];var talkCue=line[^1];
  var auto=d3 with{Timelines=[new(Guid.NewGuid(),"Auto",a.Id,60,false,[new(Guid.NewGuid(),1,CuePointer.From(chorus2),[],"second chorus"),new(Guid.NewGuid(),2,CuePointer.From(talkCue),[],"message")])],Shortcuts=[new("F6","take",PlaylistId:a.Id,Target:CuePointer.From(talkCue))]};
  var engine=new Engine(auto);engine.LoadDraft(auto,a.Id);engine.Take(2);var live=engine.State;var plan=auto.Playlists.Single(p=>p.Id==a.Id);
  var reordered=DraftChange.RemapPointers(auto,ServicePlanner.WithPlaylist(auto,ServicePlanner.Move(plan,[plan.Entries[1].Id],0)));engine.LoadDraft(reordered,a.Id);
  need(ReferenceEquals(engine.State,live)&&engine.Cursor==3&&engine.Sequence[3].GroupIndex==chorus2.GroupIndex,"reordering keeps the live snapshot and finds the same repeated chorus");
  need(reordered.Timelines![0].Events[0].Take==CuePointer.From(chorus2)&&ShortcutRules.ResolveTake(reordered.Shortcuts![0],a.Id,false,engine.Sequence)==0,"timeline and shortcut follow the same occurrence");
  var fewer=DraftChange.RemapPointers(auto,ServicePlanner.SetSequence(auto,a.Id,graceEntry,ServicePlanner.Sequence(auto.Library.Single(p=>p.Id==grace.Id),plan.Entries[0])[..2]));
  need(fewer.Timelines![0].Events[0].Take!.CueId==Guid.Empty&&fewer.Timelines[0].Events[1].Take==CuePointer.From(talkCue),"removing a repeated chorus disables its pointer instead of retargeting it");
  var folder=Path.Combine(VerificationFiles.Folder,"Plan-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);var file=Path.Combine(folder,"plan.presenter.json");
  var saved=WorkspaceFiles.Save(file,d3,null);var back=WorkspaceFiles.Open(file).Document;
  need(back.Playlists.Single(p=>p.Id==a.Id).Sections!.SequenceEqual(a2.Sections!)&&Rundown.Expand(back,back.Playlists.Single(p=>p.Id==a.Id)).Select(CuePointer.From).SequenceEqual(line.Select(CuePointer.From)),"plan survives save and reload in exact order");
  var older=Path.Combine(folder,"older.presenter.json");WorkspaceFiles.Save(older,demo,null);var text=System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(older),",\\s*\"(Section|PlannedSeconds|Note|Sections|StartsAt|Tags)\": (null|0|\"\")","");File.WriteAllText(older,text);
  need(!text.Contains("StartsAt")&&WorkspaceFiles.Open(older).Document.Playlists[0].Entries.SequenceEqual(demo.Playlists[0].Entries),"a workspace without planning fields opens unchanged");
  Directory.Delete(folder,true);
  var timed=ServicePlanner.EditEntries(a with{StartsAt="10:00"},a.Entries.Select(e=>e.Id),e=>e with{PlannedSeconds=330});var schedule=ServicePlanner.Schedule(timed);
  need(schedule[1].OffsetSeconds==330&&schedule[1].At==new TimeOnly(10,5,30)&&ServicePlanner.ParseLength("5:30")==330&&ServicePlanner.ParseLength("5")==300&&ServicePlanner.Length(3900)=="1:05:00"&&Refused<InvalidDataException>(()=>ServicePlanner.ParseLength("5:99")),"planned start times and lengths");
  var mergedIn=WorkspaceMerge.Libraries(demo,d3);var copy=mergedIn.Workspace.Playlists.Single(p=>p.Name=="Morning");need(copy.Sections!.Select(s=>s.Name).SequenceEqual(a.Sections!.Select(s=>s.Name))&&copy.Sections![0].Id!=a.Sections![0].Id&&ServicePlanner.Lines(copy).Length==ServicePlanner.Lines(a2).Length,"library import carries sections with new IDs");
  // Search
  Presentation[] find(string q)=>LibrarySearch.Find(d,q);
  need(find("grace").Length==2&&find("title:grace ccli:2002").Single().Id==other.Id&&find("author:smith").Single().Id==grace.Id&&find("section:bridge").Single().Id==grace.Id&&find("lyrics:\"grace bridge\"").Single().Id==grace.Id&&find("title=Mess").Length==0&&find("title=message").Single().Id==talk.Id&&find("grace -author:jones").Single().Id==grace.Id&&find("key:G").Length==3,"field, phrase, whole-field and excluded search");
  need(LibrarySearch.Identity(grace).Contains("1001")&&LibrarySearch.Snippet(grace,LibrarySearch.Parse("bridge"))=="Grace bridge words","same-title songs show what tells them apart");
  // Import and matching
  var outline=ServiceImport.Parse("# Worship\n1. Grace CCLI 1001 [V1, C, C, B] (5:30) // quiet intro\n- Grace\nSermon:\nJohn 3:16\n* Message (25 min)");
  need(outline.Length==6&&outline[1].Title=="Grace"&&outline[1].Seconds==330&&outline[1].Notes=="quiet intro"&&outline[4].Title=="John 3:16"&&outline[4].Seconds==0&&outline[5].Seconds==1500,"pasted outline read with headers, lengths and notes");
  var review=ServiceImport.Review(d,outline);need(review[1].Status==PlanStatus.Matched&&review[1].Song!.Id==grace.Id&&review[2].Status==PlanStatus.Ambiguous&&!review[2].Resolved&&review[2].Problem!.Contains("1001")&&review[2].Problem!.Contains("2002")&&review[4].Status==PlanStatus.Missing,"ambiguous and missing songs explained, not guessed");
  need(Refused<InvalidDataException>(()=>ServiceImport.Build(d,"Import",review)),"unresolved matches cannot be imported");
  review[2]=ServiceImport.Choose(review[2],other);review[4]=review[4] with{Decision=PlanDecision.Placeholder};var built=ServiceImport.Build(d,"Import",review,"10:30");
  need(Rundown.Expand(built.Workspace,built.Playlist).Select(o=>o.Section).SequenceEqual(["Verse 1","Chorus","Chorus","Bridge","Verse 1","Chorus","Placeholder","Title"])&&built.Playlist.Sections!.Length==2&&built.Workspace.Library.Count(p=>p.Title=="Grace")==2,"resolved import reuses the exact chosen songs and repeats");
  need(Rundown.Expand(built.Workspace,built.Playlist)[6].Cue.Visual.Elements.Length==0,"placeholder never shows plan text");
  var table=ServiceImport.Parse("Section,Length,Song,CCLI #\nWorship,4:00,\"Grace\",2002\nWorship,,Message,");need(table.Length==3&&table[0].Header&&table[1].Ccli=="2002"&&table[1].Seconds==240&&ServiceImport.Review(d,table)[1].Song!.Id==other.Id,"CSV columns in any order");
  need(Refused<InvalidDataException>(()=>ServiceImport.Parse("  \n"))&&Refused<InvalidDataException>(()=>ServiceImport.Parse("Title,Length\nGrace,abc"))&&Refused<InvalidDataException>(()=>ServiceImport.Parse("Title,CCLI\n,5"))&&Refused<InvalidDataException>(()=>ServiceImport.Parse("Title,Notes\n\"Grace,x")),"malformed plans refused with a line number");
  var unknown=ServiceImport.Review(d,ServiceImport.Parse("Grace CCLI 1001 [V1, Tag]"))[0];need(!unknown.Resolved&&unknown.Problem!.Contains("Tag")&&(unknown with{DefaultOrder=true}).Resolved,"unknown song order needs an explicit choice");
  // Library lifecycle
  var kinds=LibraryMaintenance.Duplicates(d);need(kinds.Single(k=>k.Label=="Grace").Kind==DuplicateKind.DifferentSongs&&Refused<InvalidOperationException>(()=>LibraryMaintenance.Merge(d,grace.Id,[other.Id])),"same title with different CCLI is never merged");
  var twin=Song("Grace (live)","1001","A. Smith","Bridge","Verse 1","Chorus","Verse 2") with{Tags=["Live"]};twin=twin with{Arrangements=[new(Guid.NewGuid(),"Live order",[twin.Groups[1].Id,twin.Groups[2].Id,twin.Groups[2].Id])]};
  var set=new Playlist(Guid.NewGuid(),"Twin set",[new(Guid.NewGuid(),twin.Id,twin.Arrangements[0].Id),new(Guid.NewGuid(),twin.Id)]);var shelf=new LibraryCollection(Guid.NewGuid(),"Hymns",[twin.Id,talk.Id]);
  var withTwin=d with{Library=[..d.Library,twin],Playlists=[..d.Playlists,set],LibraryCollections=[shelf]};var orderBefore=Rundown.Expand(withTwin,set).Select(o=>o.Section).ToArray();var merge=LibraryMaintenance.Merge(withTwin,grace.Id,[twin.Id]);
  need(merge.Entries==2&&merge.AddedArrangements==2&&merge.Workspace.Library.All(p=>p.Id!=twin.Id)&&Rundown.Expand(merge.Workspace,merge.Workspace.Playlists.Single(p=>p.Id==set.Id)).Select(o=>o.Section).SequenceEqual(orderBefore)&&merge.Workspace.LibraryCollections![0].Presentations.SequenceEqual([grace.Id,talk.Id])&&merge.Workspace.Library.Single(p=>p.Id==grace.Id).Tags!.Contains("Live"),"merge preserves playlist order, membership and tags");
  var odd=Song("Grace","1001","A. Smith","Verse 1","Vamp");need(Refused<InvalidOperationException>(()=>LibraryMaintenance.Merge(d with{Library=[..d.Library,odd],Playlists=[..d.Playlists,new(Guid.NewGuid(),"Odd",[new(Guid.NewGuid(),odd.Id)])]},grace.Id,[odd.Id])),"merge refused when a playlist would change");
  var edited=LibraryMaintenance.Edit(withTwin,[grace.Id,talk.Id],new(Copyright:"© Test",AddTags:["Easter","easter"],AddCollection:shelf.Id));need(edited.Library.Where(p=>p.Id==grace.Id||p.Id==talk.Id).All(p=>p.Metadata!.Copyright=="© Test"&&p.Tags!.Single()=="Easter")&&edited.Library.Single(p=>p.Id==grace.Id).Metadata!.Author=="A. Smith"&&edited.LibraryCollections![0].Presentations.Length==3&&ReferenceEquals(edited.Library.Single(p=>p.Id==other.Id),other),"bulk edit changes only chosen songs and fields");
  need(Refused<InvalidOperationException>(()=>LibraryMaintenance.RemoveUnused(d,[grace.Id]))&&LibraryMaintenance.RemoveUnused(d,[other.Id]).Library.Length==d.Library.Length-1,"a song in use cannot be deleted");
  need(Refused<InvalidOperationException>(()=>ServicePlanner.RemovePlaylist(auto,a.Id))&&ServicePlanner.RemovePlaylist(auto,b.Id).Playlists.Length==auto.Playlists.Length-1,"a playlist used by automation cannot be deleted");
 }
}
