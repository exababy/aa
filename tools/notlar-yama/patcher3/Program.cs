using System; using System.Collections.Generic; using System.Linq;
using Mono.Cecil; using Mono.Cecil.Cil;

// Bir yardımcı sınıfın tamamını (statik alanlar + yöntemler) hedef exe'ye kopyalar ve belirtilen yöntemin
// sonuna giriş yöntemine çağrı ekler.
// Kullanım: patcher3 <girdi.exe> <helper.dll> <YardımcıSınıf> <YazdırmaYöntemi> <çıktı.exe>
var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { ReadingMode = ReadingMode.Immediate });
var helper = ModuleDefinition.ReadModule(args[1]);
var src = helper.Types.First(t => t.Name == args[2]);
if (src.HasNestedTypes) throw new Exception("Yardımcı sınıfta iç içe tür (lambda vb.) olmamalı.");
if (module.Types.Any(t => t.Name == src.Name)) { Console.Error.WriteLine("Bu exe zaten yamalı: " + src.Name); return 1; }

var dst = new TypeDefinition("NetCHIEF_Smart", src.Name, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, module.TypeSystem.Object);
module.Types.Add(dst);
var fields = new Dictionary<string, FieldDefinition>();
foreach (var f in src.Fields) { var nf = new FieldDefinition(f.Name, f.Attributes, module.ImportReference(f.FieldType)); dst.Fields.Add(nf); fields[f.FullName] = nf; }
var methods = new Dictionary<string, MethodDefinition>();
foreach (var m in src.Methods) {
  var nm = new MethodDefinition(m.Name, m.Attributes, module.ImportReference(m.ReturnType));
  foreach (var p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, module.ImportReference(p.ParameterType)));
  dst.Methods.Add(nm); methods[m.FullName] = nm;
}
foreach (var m in src.Methods) {
  var nm = methods[m.FullName]; var body = nm.Body; body.InitLocals = m.Body.InitLocals; body.MaxStackSize = m.Body.MaxStackSize;
  var vars = new Dictionary<VariableDefinition, VariableDefinition>();
  foreach (var v in m.Body.Variables) { var nv = new VariableDefinition(module.ImportReference(v.VariableType)); body.Variables.Add(nv); vars[v] = nv; }
  var map = new Dictionary<Instruction, Instruction>(); var il = body.GetILProcessor();
  foreach (var ins in m.Body.Instructions) {
    Instruction n;
    switch (ins.Operand) {
      case null: n = Instruction.Create(ins.OpCode); break;
      case MethodReference mr: n = Instruction.Create(ins.OpCode, mr.DeclaringType.FullName == src.FullName ? methods[mr.Resolve().FullName] : Check(mr.DeclaringType, module.ImportReference(mr))); break;
      case FieldReference fr: n = Instruction.Create(ins.OpCode, fr.DeclaringType.FullName == src.FullName ? fields[fr.Resolve().FullName] : Check(fr.DeclaringType, module.ImportReference(fr))); break;
      case TypeReference tr: n = Instruction.Create(ins.OpCode, Check(tr, module.ImportReference(tr))); break;
      case VariableDefinition v: n = Instruction.Create(ins.OpCode, vars[v]); break;
      case ParameterDefinition p: n = Instruction.Create(ins.OpCode, nm.Parameters[p.Index]); break;
      case string s: n = Instruction.Create(ins.OpCode, s); break;
      case int i: n = Instruction.Create(ins.OpCode, i); break;
      case sbyte b: n = Instruction.Create(ins.OpCode, b); break;
      case byte b: n = Instruction.Create(ins.OpCode, b); break;
      case long l: n = Instruction.Create(ins.OpCode, l); break;
      case float f: n = Instruction.Create(ins.OpCode, f); break;
      case double d: n = Instruction.Create(ins.OpCode, d); break;
      case Instruction: case Instruction[]: n = Instruction.Create(OpCodes.Nop); n.OpCode = ins.OpCode; break;
      default: throw new Exception("Desteklenmeyen işlenen: " + ins + " / " + ins.Operand.GetType());
    }
    map[ins] = n; il.Append(n);
  }
  foreach (var ins in m.Body.Instructions) {
    if (ins.Operand is Instruction t) map[ins].Operand = map[t];
    else if (ins.Operand is Instruction[] ts) map[ins].Operand = ts.Select(x => map[x]).ToArray();
  }
  foreach (var h in m.Body.ExceptionHandlers) body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType) {
    TryStart = map[h.TryStart], TryEnd = map[h.TryEnd], HandlerStart = map[h.HandlerStart], HandlerEnd = h.HandlerEnd == null ? null : map[h.HandlerEnd],
    CatchType = h.CatchType == null ? null : module.ImportReference(h.CatchType), FilterStart = h.FilterStart == null ? null : map[h.FilterStart] });
}
T Check<T>(TypeReference declaring, T imported) { if (declaring.Scope is ModuleDefinition && declaring.FullName != src.FullName) throw new Exception("Yardımcı derlemesindeki başka türe başvuru: " + declaring.FullName); return imported; }

// Paket fişi: print_paket_hazirlik yöntemlerinde ürün başlığından ("Açıklama  Miktar  Tutar") hemen önce, yani
// müşteri / adres bölümünün altında IbanYama.Ciz çağrılır; kâğıt boyu hesabına IbanYama.KagitBoyu eklenir.
MethodDefinition H(string n) => dst.Methods.First(m => m.Name == n);
void Retarget(MethodBody body, Instruction eski, Instruction yeni) {
  foreach (var x in body.Instructions) {
    if (x.Operand == eski && x != yeni) x.Operand = yeni;
    else if (x.Operand is Instruction[] arr) for (int k = 0; k < arr.Length; k++) if (arr[k] == eski) arr[k] = yeni;
  }
  foreach (var h in body.ExceptionHandlers) {
    if (h.TryStart == eski) h.TryStart = yeni; if (h.TryEnd == eski) h.TryEnd = yeni;
    if (h.HandlerStart == eski) h.HandlerStart = yeni; if (h.HandlerEnd == eski) h.HandlerEnd = yeni; if (h.FilterStart == eski) h.FilterStart = yeni;
  }
}
int count = 0, kagit = 0;
foreach (var t in module.GetTypes().Where(t => t != dst))
  foreach (var m in t.Methods.Where(m => m.HasBody)) {
    var ins = m.Body.Instructions; var ip = m.Body.GetILProcessor();
    if (m.Name == args[3]) {
      int mik = Enumerable.Range(0, ins.Count).First(k => ins[k].OpCode == OpCodes.Ldstr && (string)ins[k].Operand == "Miktar");
      int ack = Enumerable.Range(0, mik).Last(k => ins[k].OpCode == OpCodes.Ldstr && (string)ins[k].Operand == "Açıklama");
      // deyimin başı: [e'yi yükle] [get_Graphics] [ldstr "Açıklama"]
      var gfx = ins[ack - 1]; var eYukle = ins[ack - 2];
      if (!(gfx.Operand is MethodReference gm) || gm.Name != "get_Graphics") throw new Exception("Başlık deyimi beklenen biçimde değil: " + t.Name);
      int ds = Enumerable.Range(ack, 30).First(k => ins[k].Operand is MethodReference r && r.Name == "DrawString");
      int cv = Enumerable.Range(ack, ds - ack).Last(k => ins[k].OpCode == OpCodes.Conv_R4);
      var alan = ins[cv - 1]; // ldfld / ldsfld prn_lastpoint
      var f = (FieldReference)alan.Operand; if (f.Name != "prn_lastpoint") throw new Exception("prn_lastpoint bulunamadı: " + t.Name);
      bool statik = alan.OpCode == OpCodes.Ldsfld;
      var yeni = new List<Instruction>();
      if (!statik) yeni.Add(Instruction.Create(OpCodes.Ldarg_0));
      yeni.Add(Instruction.Create(eYukle.OpCode)); if (eYukle.Operand != null) yeni[yeni.Count - 1].Operand = eYukle.Operand;
      yeni.Add(Instruction.Create(gfx.OpCode, (MethodReference)gfx.Operand));
      if (!statik) yeni.Add(Instruction.Create(OpCodes.Ldarg_0));
      yeni.Add(Instruction.Create(alan.OpCode, f));
      yeni.Add(Instruction.Create(OpCodes.Call, H("Ciz")));
      yeni.Add(Instruction.Create(statik ? OpCodes.Stsfld : OpCodes.Stfld, f));
      foreach (var y in yeni) ip.InsertBefore(eYukle, y);
      Retarget(m.Body, eYukle, yeni[0]);
      count++; Console.WriteLine("  IBAN bölümü bağlandı: " + t.Name + "." + m.Name);
    }
    // kâğıt boyu: bu yazdırma yöntemini bağlayan yerlerdeki new PaperSize(ad, en, boy)
    for (int i = 0; i < ins.Count; i++) {
      if (ins[i].OpCode != OpCodes.Ldftn || ((MethodReference)ins[i].Operand).Name != args[3]) continue;
      for (int k = i; k >= Math.Max(0, i - 80); k--) {
        if (ins[k].OpCode == OpCodes.Newobj && ((MethodReference)ins[k].Operand).DeclaringType.Name == "PaperSize") {
          if (!(ins[k - 1].Operand is MethodReference pr && pr.Name == "KagitBoyu")) { ip.InsertBefore(ins[k], Instruction.Create(OpCodes.Call, H("KagitBoyu"))); kagit++; i++; Console.WriteLine("  kâğıt boyu bağlandı: " + t.Name + "." + m.Name); }
          break;
        }
      }
    }
  }
if (count == 0) throw new Exception("Paket fişi yöntemi bulunamadı.");
var args6 = args[4];
module.Write(args6);
Console.WriteLine($"Yamalandı: {src.Name} → {args[3]} ({count} çıkış noktası, {dst.Methods.Count} yöntem, {dst.Fields.Count} alan). Başvurular: " + string.Join(", ", module.AssemblyReferences.Select(a => a.Name + " " + a.Version)));
return 0;
