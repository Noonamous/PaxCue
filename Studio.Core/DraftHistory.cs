namespace Studio.Core;
public sealed record DraftRevision(Workspace Workspace,Guid Playlist,OrderShift? Order=null);
public sealed class DraftHistory{
 readonly List<DraftRevision> undo=[],redo=[];readonly int limit;
 public DraftHistory(int limit=40){this.limit=Math.Clamp(limit,1,100);}
 public IEnumerable<Workspace> Documents=>undo.Concat(redo).Select(r=>r.Workspace);public bool CanUndo=>undo.Count>0;public bool CanRedo=>redo.Count>0;
 void Push(List<DraftRevision> stack,DraftRevision revision){stack.Add(revision);if(stack.Count>limit)stack.RemoveAt(0);}
 public void Commit(DraftRevision before){Push(undo,before);redo.Clear();}
 public DraftRevision? Undo(DraftRevision current){if(undo.Count==0)return null;var previous=undo[^1];undo.RemoveAt(undo.Count-1);Push(redo,current with{Order=previous.Order?.Reverse()});return previous;}
 public DraftRevision? Redo(DraftRevision current){if(redo.Count==0)return null;var next=redo[^1];redo.RemoveAt(redo.Count-1);Push(undo,current with{Order=next.Order?.Reverse()});return next;}
 public void Reset(){undo.Clear();redo.Clear();}
}
