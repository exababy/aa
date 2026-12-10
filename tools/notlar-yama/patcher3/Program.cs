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

// Paket fişi alt yazısı: print_paket_hazirlik yöntemlerinde "SAS Smart Suite..." DrawString çağrısının
// metin, punto, stil ve sol boşluk değerleri yardımcıdan geçirilir (iban.txt yoksa değerler aynen döner).
MethodDefinition H(string n) => dst.Methods.First(m => m.Name == n);
int count = 0;
foreach (var t in module.GetTypes().Where(t => t != dst))
  foreach (var m in t.Methods.Where(m => m.HasBody && m.Name == args[3])) {
    var ins = m.Body.Instructions; var ip = m.Body.GetILProcessor();
    for (int i = 0; i < ins.Count; i++) {
      if (ins[i].OpCode != OpCodes.Ldstr || !((string)ins[i].Operand).StartsWith("SAS Smart Suite")) continue;
      int end = i; while (end < ins.Count && !(ins[end].Operand is MethodReference mr && mr.Name == "DrawString")) end++;
      if (end >= ins.Count || end - i > 20) throw new Exception("DrawString bulunamadı: " + t.Name);
      var r4 = Enumerable.Range(i, end - i).Where(k => ins[k].OpCode == OpCodes.Ldc_R4).ToList();
      var font = Enumerable.Range(i, end - i).First(k => ins[k].OpCode == OpCodes.Newobj && ((MethodReference)ins[k].Operand).DeclaringType.Name == "Font");
      if (r4.Count != 2 || ((MethodReference)ins[font].Operand).Parameters.Count != 3) throw new Exception("Beklenmeyen çağrı biçimi: " + t.Name);
      // sondan başa doğru eklenir ki dizinler kaymasın
      ip.InsertAfter(ins[r4[1]], Instruction.Create(OpCodes.Call, H("Sol")));
      ip.InsertBefore(ins[font], Instruction.Create(OpCodes.Call, H("Stil")));
      ip.InsertAfter(ins[r4[0]], Instruction.Create(OpCodes.Call, H("Punto")));
      ip.InsertAfter(ins[i], Instruction.Create(OpCodes.Call, H("Metin")));
      count++; Console.WriteLine("  alt yazı bağlandı: " + t.Name + "." + m.Name); i += 8;
    }
  }
if (count == 0) throw new Exception("Alt yazı bulunamadı.");
var args6 = args[4];
module.Write(args6);
Console.WriteLine($"Yamalandı: {src.Name} → {args[3]} ({count} çıkış noktası, {dst.Methods.Count} yöntem, {dst.Fields.Count} alan). Başvurular: " + string.Join(", ", module.AssemblyReferences.Select(a => a.Name + " " + a.Version)));
return 0;
