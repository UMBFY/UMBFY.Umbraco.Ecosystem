/**
 * Arabic UI text. Umbraco applies right-to-left layout from the culture, so no component
 * here sets a direction itself.
 */

export default {
  umbfyPropertyRules: {
    name: "قواعد الخصائص",
    description:
      "إظهار الخصائص أو إخفاؤها أو تعطيلها أو جعلها مطلوبة بشروط، بناءً على قيمة خصائص أخرى. بدون كتابة أي كود.",

    properties: "الخصائص",
    searchProperties: "البحث في الخصائص",
    searchPropertiesPlaceholder: "الاسم أو المعرف أو المحرر",
    noPropertiesMatch: "لا توجد خاصية تطابق بحثك.",
    selectedCount: "تم تحديد %0%",
    selected: "محدد",
    ungrouped: "خصائص أخرى",
    mandatory: "مطلوب",
    mandatoryOnContentType: "هذه الخاصية مُعلَّمة كمطلوبة في نوع المحتوى نفسه.",
    variesByCulture: "يختلف حسب اللغة",
    variesByCultureHint: "تحتفظ هذه الخاصية بقيمة منفصلة لكل لغة.",
    inherited: "موروث",
    inheritedHint: "تأتي هذه الخاصية من تركيب (composition).",
    operatorNotSupportedHere: "محرر هذه الخاصية لا يدعم المقارنة التي تحتاجها هذه القاعدة.",

    conditionalRequired: "هذا الحقل مطلوب بموجب قاعدة خصائص.",
  },
} as const;
