<div dir="rtl">

# Organization: دليل التشغيل

[English](../en/README.md)

Organization حزمة واحدة تعمل بوضعين. نشر واحد يشغل **الخدمة المركزية** (`Organization:Mode=Central`): تحفظ شجرة
وحدات كل مؤسسة عميلة وأشخاصها ومناصبها وبذور المستأجرين والروابط. وكل نشر، بما فيه المركزي، يشغل **الموصل**
(connector): يسحب بذور النشر وتغييرات المؤسسات من الخدمة المركزية إلى نسخة متماثلة (replica) في قاعدة بيانات كل مستأجر.

</div>

```
                 identity service (one issuer)
                   ▲ client credentials        ▲ users sign in
                   │                           │
Deployment A (central)                         Deployment B (a connector)
  core pool: Organization, Mode=Central  ◄──── gateway: /api/organization/*        → A (management API)
    organization database (platform level)       /api/organization/local/*  → B's core pool
    connector → its own tenants                  everything else            → B's core pool
                                          ◄──── B's connector: seeds, feed, status reports
                                                 B's seed reconciler creates the tenants, B's replicas serve them
```

<div dir="rtl">

| الصفحة | المحتوى |
| --- | --- |
| [الإعداد](setup.md) | النشر المركزي، ونشر موصل، وعميل الهوية، والبوابة، ومضيف Blazor |
| [مرجع الإعدادات](settings.md) | كل إعداد، وأين يوضع، وقيمته الافتراضية |
| [بذور المستأجرين](seeds.md) | كيف تحصل وحدة على مستأجر خاص بها في نشر ما، والحالة التي يبلغ عنها |
| [فئات المنشورات](categories.md) | فئات القسم، والرمز `*` (كل الفئات)، وكيف يطابقه المستهلكون |
| [روابط المستأجرين](links.md) | الروابط بين المستأجرين الأشقاء: القدرات والإعدادات والطلب والقبول والإلغاء |
| [الكيان القانوني](legal-entity.md) | الكيان القانوني للمستأجر: الحقول والقواعد والصلاحيات والواجهة والعقد الذي تقرؤه الوحدات الأخرى |
| [مستخدم جديد](new-user.md) | الأشخاص ← مستخدم جديد…: حساب في خدمة الهوية، والشخص، ورابط لتعيين كلمة المرور |
| [أداة اختيار المستخدمين](user-picker.md) | نافذة `picker:user`، ومن يحصل عليها، وما تعرضه، ومساراتها، والـ lookup `organization.people` |
| [الـ Lookups](lookups.md) | `organization.units` و`organization.unit-paths` و`organization.positions` و`organization.people`: المفاتيح والأشجار والنطاق |
| [حل المشكلات](troubleshooting.md) | الأعراض وأسبابها وحلولها، ومنها ثغرتان معروفتان في هذا الإصدار التجريبي |

يشرح [README](../../README.md) في المستودع الواجهة البرمجية والبناء وبيئة التجربة (playground) وخطوات الإصدار.

</div>
