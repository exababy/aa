using System; using System.Collections.Generic; using System.Linq;
using Mono.Cecil; using Mono.Cecil.Cil;

// Kullanım: patcher <girdi.exe> <helper.dll> <çıktı.exe>
var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { ReadingMode = ReadingMode.Immediate });
var helper = ModuleDefinition.ReadModule(args[1]);
var src = helper.Types.First(t => t.Name == "NotlarYama").Methods.First(m => m.Name == "Uygula");
var target = module.Types.First(t => t.Name == "ACIKLAMA");
if (target.Methods.Any(m => m.Name == "NotlarYama_Uygula")) { Console.Error.WriteLine("Bu exe zaten yamalı."); return 1; }

var dst = new MethodDefinition("NotlarYama_Uygula", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, module.TypeSystem.Void);
foreach (var p in src.Parameters) dst.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, module.ImportReference(p.ParameterType)));
dst.Body.InitLocals = true; dst.Body.MaxStackSize = src.Body.MaxStackSize;
var vars = new Dictionary<VariableDefinition, VariableDefinition>();
foreach (var v in src.Body.Variables) { var nv = new VariableDefinition(module.ImportReference(v.VariableType)); dst.Body.Variables.Add(nv); vars[v] = nv; }
var map = new Dictionary<Instruction, Instruction>();
var il = dst.Body.GetILProcessor();
foreach (var ins in src.Body.Instructions) {
  Instruction n;
  switch (ins.Operand) {
    case null: n = Instruction.Create(ins.OpCode); break;
    case MethodReference m: if (m.DeclaringType.Scope is ModuleDefinition) throw new Exception("Yardımcı içi çağrı: " + m); n = Instruction.Create(ins.OpCode, module.ImportReference(m)); break;
    case FieldReference f: n = Instruction.Create(ins.OpCode, module.ImportReference(f)); break;
    case TypeReference t: n = Instruction.Create(ins.OpCode, module.ImportReference(t)); break;
    case VariableDefinition v: n = Instruction.Create(ins.OpCode, vars[v]); break;
    case ParameterDefinition p: n = Instruction.Create(ins.OpCode, dst.Parameters[p.Index]); break;
    case string s: n = Instruction.Create(ins.OpCode, s); break;
    case int i: n = Instruction.Create(ins.OpCode, i); break;
    case sbyte b: n = Instruction.Create(ins.OpCode, b); break;
    case byte b: n = Instruction.Create(ins.OpCode, b); break;
    case long l: n = Instruction.Create(ins.OpCode, l); break;
    case float f: n = Instruction.Create(ins.OpCode, f); break;
    case double d: n = Instruction.Create(ins.OpCode, d); break;
    case Instruction: case Instruction[]: n = Instruction.Create(OpCodes.Nop); n.OpCode = ins.OpCode; break; // hedefler aşağıda bağlanır
    default: throw new Exception("Desteklenmeyen işlenen: " + ins + " / " + ins.Operand.GetType());
  }
  map[ins] = n; il.Append(n);
}
foreach (var ins in src.Body.Instructions) {
  if (ins.Operand is Instruction t) map[ins].Operand = map[t];
  else if (ins.Operand is Instruction[] ts) map[ins].Operand = ts.Select(x => map[x]).ToArray();
}
foreach (var h in src.Body.ExceptionHandlers) dst.Body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType) {
  TryStart = map[h.TryStart], TryEnd = map[h.TryEnd], HandlerStart = map[h.HandlerStart], HandlerEnd = h.HandlerEnd == null ? null : map[h.HandlerEnd],
  CatchType = h.CatchType == null ? null : module.ImportReference(h.CatchType), FilterStart = h.FilterStart == null ? null : map[h.FilterStart] });
target.Methods.Add(dst);

// InitializeComponent sonunda çağır: her "ret" → ldarg.0; call NotlarYama_Uygula; ret
var init = target.Methods.First(m => m.Name == "InitializeComponent");
var ip = init.Body.GetILProcessor(); int count = 0;
foreach (var ret in init.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList()) {
  ret.OpCode = OpCodes.Ldarg_0; // dallanma hedefleri bozulmasın diye komut yerinde dönüştürülür
  var call = Instruction.Create(OpCodes.Call, dst); ip.InsertAfter(ret, call); ip.InsertAfter(call, Instruction.Create(OpCodes.Ret)); count++;
}
module.Write(args[2]);
Console.WriteLine($"Yamalandı: {args[2]} ({count} çıkış noktası, {dst.Body.Instructions.Count} komut). Derleme adı: {module.Assembly.Name.FullName}, imzalı: {module.Attributes.HasFlag(ModuleAttributes.StrongNameSigned)}");
return 0;
