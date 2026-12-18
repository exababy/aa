using System; using System.Linq; using System.Collections.Generic; using Mono.Cecil; using Mono.Cecil.Cil;
// Özgün ve yamalı exe'yi yöntem yöntem karşılaştırır: nelerin değiştiğini ve nelerin aynı kaldığını listeler.
// Kullanım: diff <özgün.exe> <yamalı.exe>
var a = ModuleDefinition.ReadModule(args[0]); var b = ModuleDefinition.ReadModule(args[1]);
string Sig(MethodDefinition m) => m.HasBody ? string.Join("\n", m.Body.Instructions.Select(i => i.OpCode + " " + (i.Operand is Instruction t ? "@" + m.Body.Instructions.IndexOf(t) : i.Operand is Instruction[] ts ? string.Join(",", ts.Select(x => m.Body.Instructions.IndexOf(x))) : i.Operand is VariableDefinition v ? "v" + v.Index : i.Operand is ParameterDefinition p ? "p" + p.Index : i.Operand?.ToString()))) : "";
var ta = a.GetTypes().ToDictionary(t => t.FullName); var tb = b.GetTypes().ToDictionary(t => t.FullName);
int same = 0, total = 0;
foreach (var t in tb.Values) {
  if (!ta.TryGetValue(t.FullName, out var o)) { Console.WriteLine($"YENİ SINIF   {t.FullName} ({t.Methods.Count} yöntem, {t.Fields.Count} alan)"); continue; }
  var ma = o.Methods.ToDictionary(m => m.FullName);
  foreach (var m in t.Methods) { total++;
    if (!ma.TryGetValue(m.FullName, out var om)) { Console.WriteLine($"YENİ YÖNTEM  {t.Name}.{m.Name} ({m.Body.Instructions.Count} komut)"); continue; }
    if (Sig(m) == Sig(om)) { same++; continue; }
    Console.WriteLine($"DEĞİŞEN      {t.Name}.{m.Name}: {om.Body.Instructions.Count} → {m.Body.Instructions.Count} komut");
  }
  if (t.Fields.Count != o.Fields.Count) Console.WriteLine($"ALAN SAYISI  {t.Name}: {o.Fields.Count} → {t.Fields.Count}");
}
foreach (var t in ta.Values) if (!tb.ContainsKey(t.FullName)) Console.WriteLine("SİLİNEN SINIF " + t.FullName);
Console.WriteLine($"Aynı kalan yöntem: {same} / {total}; sınıf sayısı {ta.Count} → {tb.Count}");
string H(EmbeddedResource r) => Convert.ToBase64String(System.Security.Cryptography.SHA1.HashData(r.GetResourceData()));
var ra = a.Resources.OfType<EmbeddedResource>().ToDictionary(r => r.Name, H); var rb = b.Resources.OfType<EmbeddedResource>().ToDictionary(r => r.Name, H);
Console.WriteLine($"Gömülü kaynaklar (ekran tasarımları, resimler): {ra.Count} → {rb.Count}, içeriği aynı olan: {rb.Count(k => ra.TryGetValue(k.Key, out var h) && h == k.Value)}");
Console.WriteLine("Başvurulan kitaplıklar aynı mı: " + a.AssemblyReferences.Select(r => r.FullName).OrderBy(x => x).SequenceEqual(b.AssemblyReferences.Select(r => r.FullName).OrderBy(x => x)));
