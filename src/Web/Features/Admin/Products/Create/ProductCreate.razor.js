export async function previewUrl(stream, type) {
    const data = await stream.arrayBuffer();
    return URL.createObjectURL(new Blob([data], { type }));
}
