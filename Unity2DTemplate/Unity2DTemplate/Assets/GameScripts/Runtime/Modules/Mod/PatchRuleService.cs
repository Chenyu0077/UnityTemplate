using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ZEngine.Manager.Log;

namespace GameScripts.Modules.Mod
{

/// <summary>
/// 补丁规则服务，负责根据预定义的规则对字段进行修改
/// </summary>
public class PatchRuleService
{
    private readonly List<PatchRule> Rules = new List<PatchRule>();

    public PatchRuleService()
    {
        // 注册默认的字段修改规则
        RegisterPatchRule<int>(new HashSet<PatchOp> { PatchOp.Add, PatchOp.Subtract, PatchOp.Multiply, PatchOp.Divide, PatchOp.Replace });
        RegisterPatchRule<float>(new HashSet<PatchOp> { PatchOp.Add, PatchOp.Subtract, PatchOp.Multiply, PatchOp.Divide, PatchOp.Replace });
        RegisterPatchRule<double>(new HashSet<PatchOp> { PatchOp.Add, PatchOp.Subtract, PatchOp.Multiply, PatchOp.Divide, PatchOp.Replace });
        RegisterPatchRule<long>(new HashSet<PatchOp> { PatchOp.Add, PatchOp.Subtract, PatchOp.Multiply, PatchOp.Divide, PatchOp.Replace });
        RegisterPatchRule<bool>(new HashSet<PatchOp> { PatchOp.Replace });
        RegisterPatchRule<string>(new HashSet<PatchOp> { PatchOp.Replace, PatchOp.Append });
        RegisterPatchRule<IList>(new HashSet<PatchOp> { PatchOp.Append, PatchOp.Remove, PatchOp.Clear, PatchOp.Replace });
    }

    /// <summary>
    /// 注册字段修改规则
    /// </summary>
    private void RegisterPatchRule<T>(HashSet<PatchOp> allowedOps)
    {
        var rule = new PatchRule
        {
            FieldType = typeof(T),
            AllowedOps = allowedOps
        };
        Rules.Add(rule);
    }


    /// <summary>
    /// 判断操作是否允许。
    /// 注意匹配顺序按 Rules 注册顺序（int/float/.../string/IList），
    /// 对 List<T> 等类型会落到 IList 规则，自定义集合实现 IList 时也会被 IList 规则截胡——
    /// 若需对自定义集合走复杂类分支，应在此前插入更具体的规则。
    /// </summary>
    private bool IsOpAllowed(Type fieldType, PatchOp op)
    {
        foreach (var rule in Rules)
        {
            if (rule.FieldType.IsAssignableFrom(fieldType))
            {
                return rule.AllowedOps.Contains(op);
            }
        }

        // 复杂类（非数值/bool/string/IList）允许 Merge 和 Replace：
        // Merge 按 JSON 合并字段保留未提及字段；Replace 整体用 JSON 反序列化替换
        if ((op == PatchOp.Merge || op == PatchOp.Replace) && IsComplexType(fieldType))
        {
            return true;
        }

        LogManager.Instance.Warning($"[PatchRule] Type [{fieldType.Name}] has no patch rule");
        return false;
    }

    /// <summary>
    /// 是否为复杂类型（非基础类型、非 IList）
    /// </summary>
    private bool IsComplexType(Type type)
    {
        if (type == null) return false;
        if (type == typeof(int) || type == typeof(float) ||
            type == typeof(double) || type == typeof(long) ||
            type == typeof(bool) || type == typeof(string))
            return false;
        if (typeof(IList).IsAssignableFrom(type))
            return false;
        return true;
    }


    private PatchOp? ConvertToOp(string op)
    {
        if (Enum.TryParse(op, out PatchOp result))
        {
            return result;
        }
        LogManager.Instance.Warning($"[PatchRule] Invalid patch op: {op}, skip this patch item");
        return null; // 无效操作返回 null，由调用方跳过，避免误当 Replace 处理
    }

    /// <summary>
    /// 字段修改
    /// </summary>
    /// <param name="op"></param>
    /// <param name="fieldName"></param>
    public object PatchField(object originValue, Type fieldType, FieldItem fieldItem)
    {
        if (fieldItem == null)
        {
            LogManager.Instance.Warning($"[PatchRule] FieldItem is null");
            return originValue;
        }

        object currentValue = originValue;
        foreach (var patchItem in fieldItem.patchItems)
        {
            var op = ConvertToOp(patchItem.op);
            // 无效 op 跳过，不做默认替换，防止误改数据
            if (op == null)
                continue;

            if (!IsOpAllowed(fieldType, op.Value))
            {
                LogManager.Instance.Warning($"[PatchRule] Type [{fieldType.Name}] not allow op [{op.Value}]");
                continue;
            }

            currentValue = ApplyPatch(currentValue, fieldType, op.Value, patchItem.value);
        }
        return currentValue;
    }


    private object ApplyPatch(object originValue, Type type, PatchOp op, string value)
    {
        if (originValue == null)
        {
            LogManager.Instance.Warning($"[PatchRule] OriginValue is null");
            return null;
        }
        if (value == null)
        {
            LogManager.Instance.Warning($"[PatchRule] Value is null");
            return originValue;
        }

        // 数值类型
        if (type == typeof(int) || type == typeof(float) ||
            type == typeof(double) || type == typeof(long))
        {
            var number = Convert.ToDouble(originValue);
            var delta  = Convert.ToDouble(value);
            switch (op)
            {
                case PatchOp.Add:      number += delta; break;
                case PatchOp.Subtract: number -= delta; break;
                case PatchOp.Multiply: number *= delta; break;
                case PatchOp.Divide:
                    if (Math.Abs(delta) < double.Epsilon)
                    {
                        LogManager.Instance.Warning("[PatchRule] Divide by zero in PatchField");
                        return originValue;
                    }
                    number /= delta;
                break;
                case PatchOp.Replace:
                    number = delta;
                    break;
            }
            return Convert.ChangeType(number, type);
        }
        // bool
        if (type == typeof(bool))
        {
            if (op == PatchOp.Replace &&
                bool.TryParse(value, out var boolVal))
            {
                return boolVal;
            }
            return originValue;
        }
        // string
        if (type == typeof(string))
        {
            if (op == PatchOp.Replace)
                return value;
            if (op == PatchOp.Append)
                return (originValue?.ToString() ?? string.Empty) + value;
            return originValue;
        }
        // List<TElement>
        if (typeof(IList).IsAssignableFrom(type))
        {
            var list = originValue as IList;
            if (list == null)
                return originValue;
            switch (op)
            {
                case PatchOp.Append:
                    var element = ConvertToElement(list, value);
                    // 复杂元素反序列化失败时返回 null，跳过添加避免插入 null 元素
                    if (element != null)
                        list.Add(element);
                    break;
                case PatchOp.Remove:
                    var removeOk = int.TryParse(value, out int removeIndex);
                    if (removeOk && removeIndex >= 0 && removeIndex < list.Count)
                        list.RemoveAt(removeIndex);
                    break;
                case PatchOp.Clear:
                    list.Clear();
                    break;
                case PatchOp.Replace:
                    return JsonConvert.DeserializeObject(value, type);
            }
            return list;
        }
        // 复杂类：目前支持整体 Replace（value 是 JSON）和 Merge（按字段合并，保留未提及字段）
        if (op == PatchOp.Replace)
        {
            try
            {
                // value 是 JSON 字符串
                var newValue = JsonConvert.DeserializeObject(value, type);
                return newValue;
            }
            catch (Exception e)
            {
                LogManager.Instance.Warning($"[PatchRule] Patch Replace failed: {e}");
            }
        }
        else if (op == PatchOp.Merge)
        {
            return MergeObject(originValue, type, value);
        }
        return originValue;
    }

    /// <summary>
    /// 将 value（JSON）反序列化为同类型对象，逐字段覆盖到 originValue 上；
    /// JSON 中未提及的字段保留原值。仅处理 public 字段与可读可写属性。
    /// </summary>
    private object MergeObject(object originValue, Type type, string value)
    {
        if (originValue == null || string.IsNullOrEmpty(value))
            return originValue;

        object patch;
        try
        {
            patch = JsonConvert.DeserializeObject(value, type);
        }
        catch (Exception e)
        {
            LogManager.Instance.Warning($"[PatchRule] Patch Merge deserialize failed: {e}");
            return originValue;
        }

        if (patch == null)
            return originValue;

        // 合并字段
        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.IsInitOnly) // readonly 字段跳过
                continue;
            // 值类型字段无法区分"JSON 设为默认值"与"JSON 未提及"，跳过避免误覆盖成 0/false
            if (!field.FieldType.IsClass && !field.FieldType.IsInterface)
                continue;
            var newVal = field.GetValue(patch);
            // 引用类型：非 null 表示 JSON 显式提供了该字段
            if (newVal != null)
                field.SetValue(originValue, newVal);
        }

        // 合并可读可写属性
        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite)
                continue;
            // 跳过索引器
            if (prop.GetIndexParameters().Length > 0)
                continue;
            // 值类型属性同样跳过，避免误覆盖
            if (!prop.PropertyType.IsClass && !prop.PropertyType.IsInterface)
                continue;
            try
            {
                var newVal = prop.GetValue(patch);
                if (newVal != null)
                    prop.SetValue(originValue, newVal);
            }
            catch (Exception e)
            {
                LogManager.Instance.Warning($"[PatchRule] Patch Merge property [{prop.Name}] failed: {e}");
            }
        }

        return originValue;
    }


    /// <summary>
    /// 根据 List 元素类型，把 string 转成实际元素
    /// </summary>
    private object ConvertToElement(IList list, string value)
    {
        // 如果是 List<T>，获取 T 的类型；如果是非泛型的 IList，就当作 object 处理
        var elementType = list.GetType().IsGenericType ? list.GetType().GetGenericArguments()[0] : typeof(object);
        // 简单处理：根据基础类型做转换，转换失败返回 null 由调用方决定是否加入
        if (elementType == typeof(int))
            return int.TryParse(value, out var iv) ? iv : TryDefault(value, elementType);
        if (elementType == typeof(float))
            return float.TryParse(value, out var fv) ? fv : TryDefault(value, elementType);
        if (elementType == typeof(double))
            return double.TryParse(value, out var dv) ? dv : TryDefault(value, elementType);
        if (elementType == typeof(long))
            return long.TryParse(value, out var lv) ? lv : TryDefault(value, elementType);
        if (elementType == typeof(bool))
            return bool.TryParse(value, out var bv) ? bv : TryDefault(value, elementType);
        if (elementType == typeof(string))
            return value;
        // 复杂元素用 JSON 反序列化
        try
        {
            return JsonConvert.DeserializeObject(value, elementType);
        }
        catch (Exception e)
        {
            LogManager.Instance.Warning($"[PatchRule] ConvertToElement deserialize failed for [{elementType.Name}]: {e}");
            return null;
        }
    }

    /// <summary>
    /// 数值转换失败时的兜底：返回类型默认值并记录，避免抛异常中断整个 PatchField
    /// </summary>
    private object TryDefault(string value, Type elementType)
    {
        LogManager.Instance.Warning($"[PatchRule] ConvertToElement: failed to parse [{value}] as [{elementType.Name}], using default");
        return elementType.IsValueType ? System.Activator.CreateInstance(elementType) : null;
    }
}


/// <summary>
/// 补丁规则
/// </summary>
public class PatchRule
{
    public Type FieldType;
    public HashSet<PatchOp> AllowedOps;
}

/// <summary>
/// Patch操作类型
/// </summary>
public enum PatchOp
{
    Add,        // 数值+
    Subtract,   // 数值-
    Multiply,   // 数值*
    Divide,     // 数值/
    Replace,    // 替换字段
    Remove,     // 删除元素
    Append,     // 追加到List
    Merge,      // 合并对象/字典
    Clear       // 清空集合
}
}


