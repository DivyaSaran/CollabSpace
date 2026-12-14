window.collabSpaceFolderUpload = {
    uploadSelectedFolder: async function (inputElementId, subPath) {
        const input = document.getElementById(inputElementId);
        if (!input || !input.files || input.files.length === 0) {
            return { ok: false, message: "No folder selected." };
        }

        const formData = new FormData();
        formData.append("subPath", subPath || "");

        for (let i = 0; i < input.files.length; i++) {
            const f = input.files[i];
            const rel = f.webkitRelativePath && f.webkitRelativePath.length > 0
                ? f.webkitRelativePath
                : f.name;
            formData.append("files", f, f.name);
            formData.append("relativePaths", rel);
        }

        try {
            const response = await fetch("/api/user-workspace/upload-folder", {
                method: "POST",
                body: formData
            });

            input.value = "";

            if (!response.ok) {
                const errText = await response.text();
                return { ok: false, message: errText || "Folder upload failed." };
            }

            const data = await response.json();
            return { ok: true, count: data.savedCount || 0 };
        } catch (err) {
            return { ok: false, message: err.message || "Network error during folder upload." };
        }
    }
};