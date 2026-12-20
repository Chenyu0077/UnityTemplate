# MVC 生成与接入

本文件已并入 [MVC 代码规范](mvc-spec.md)，不再维护第二份正文。

- 新面板使用 `bindingMode: "typed"`，从 `AutoGenerate/FGUI/<包>/` 读取 `m_` 成员链。
- 旧面板继续用 `bindingMode: "path"`，必须显式提供 `type`。
- 骨架模板位于 `templates/mvc/`，由 `generate_mvc.py` 从文件读取。
- 唯一可运行参考是 `Assets/GameScripts/Runtime/UI/Template/`，受保护，禁止删除或改成业务面板。
