/**
 * UMBFY Smart Media Picker: a property editor UI for the native Umbraco.MediaPicker3 schema. The schema contributes its
 * own settings (accepted types, multiple, amount, start node, focal point, crops); these are the upload settings.
 */
export const SMART_MEDIA_PICKER_UI_ALIAS = "Umbfy.MediaOrder.SmartMediaPicker";

const toggle = (alias: string, label: string, description: string) => ({
  alias,
  label,
  description,
  propertyEditorUiAlias: "Umb.PropertyEditorUi.Toggle",
});

export const smartMediaPickerManifest = {
  type: "propertyEditorUi",
  alias: SMART_MEDIA_PICKER_UI_ALIAS,
  name: "UMBFY Smart Media Picker Property Editor UI",
  element: () => import("./smart-media-picker.element.js"),
  meta: {
    label: "UMBFY Smart Media Picker",
    propertyEditorSchemaAlias: "Umbraco.MediaPicker3",
    icon: "icon-pictures-alt-2",
    group: "#propertyEditorUIGroups_media",
    keywords: ["media", "image", "upload", "folder", "gallery", "file", "umbfy"],
    supportsReadOnly: true,
    settings: {
      properties: [
        toggle("allowBrowse", "Allow choosing existing media", "Show the native Choose button and media picker."),
        toggle("allowUploadFiles", "Allow uploading files", "Upload one or more files straight from this property."),
        toggle("allowUploadFolder", "Allow uploading folders", "Upload a folder and keep its sub-folders (Smart Folder Import)."),
        toggle("allowDragDrop", "Enable drag and drop", "Drop files or folders onto the property to upload them."),
        toggle("autoSelectUploads", "Select uploaded media", "Add uploaded media to the property (within its limits)."),
        {
          alias: "allowedExtensions",
          label: "Allowed file extensions",
          description: "Comma separated, e.g. jpg, png, webp. Empty = whatever the site allows. Never widens the site's upload rules.",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.TextBox",
        },
        {
          alias: "maxFileSizeMb",
          label: "Maximum file size (MB)",
          description: "0 = the site's limit.",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.Integer",
          config: [{ alias: "min", value: 0 }],
        },
        {
          alias: "maxFilesPerUpload",
          label: "Maximum files per upload",
          description: "0 = no property limit (the server's import limits still apply).",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.Integer",
          config: [{ alias: "min", value: 0 }],
        },
        {
          alias: "uploadFolder",
          label: "Upload folder",
          description: "Where uploads go. Empty = Media root (only for users who may add media there).",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.MediaEntityPicker",
          config: [{ alias: "validationLimit", value: { min: 0, max: 1 } }],
        },
        {
          alias: "uploadFolderPattern",
          label: "Sub-folder pattern",
          description:
            "Optional folders below the upload folder, e.g. Products/{ContentKey} or Campaigns/{Year}/{Month}. {ContentKey} is the page's stable key; unsaved pages use the upload folder.",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.TextBox",
        },
        toggle("allowChooseDestination", "Let editors change the upload folder", "Within the folders they have access to."),
        toggle("includeRootFolder", "Create the uploaded folder itself", "Off = upload only what is inside the chosen folder."),
        {
          alias: "folderConflict",
          label: "If a folder already exists",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.Select",
          config: [
            {
              alias: "items",
              value: [
                { name: "Merge into it", value: "merge" },
                { name: "Create a new folder with a unique name", value: "rename" },
                { name: "Skip the folder", value: "skip" },
              ],
            },
          ],
        },
        {
          alias: "fileConflict",
          label: "If a file already exists",
          description: "Existing media is never overwritten.",
          propertyEditorUiAlias: "Umb.PropertyEditorUi.Select",
          config: [
            {
              alias: "items",
              value: [
                { name: "Rename the incoming file", value: "rename" },
                { name: "Keep both with the same name", value: "keepBoth" },
                { name: "Skip the file", value: "skip" },
              ],
            },
          ],
        },
        toggle("showDetails", "Show file details", "Offer a table with type, size and dimensions of the selected media."),
      ],
      defaultData: [
        { alias: "allowBrowse", value: true },
        { alias: "allowUploadFiles", value: true },
        { alias: "allowUploadFolder", value: true },
        { alias: "allowDragDrop", value: true },
        { alias: "autoSelectUploads", value: true },
        { alias: "maxFileSizeMb", value: 0 },
        { alias: "maxFilesPerUpload", value: 0 },
        { alias: "allowChooseDestination", value: true },
        { alias: "includeRootFolder", value: true },
        { alias: "folderConflict", value: "merge" },
        { alias: "fileConflict", value: "rename" },
        { alias: "showDetails", value: true },
      ],
    },
  },
} as const;
