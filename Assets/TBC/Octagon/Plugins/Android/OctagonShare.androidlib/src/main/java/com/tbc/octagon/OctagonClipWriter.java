package com.tbc.octagon;

import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.MediaMuxer;

import java.io.File;
import java.nio.ByteBuffer;

/**
 * Octagon Clash (Build 014): writes the vertical clip of a finish. The game renders each frame itself and hands it over as I420 (the
 * Y plane, then U and V at half size, the top row first); this encodes it to H.264 and puts it in an MP4, without sound. Called from
 * Runtime/Presentation/KoClip.cs through AndroidJavaObject, one call a frame, on the game's own thread: begin, frame..., end (or cancel).
 * Every call answers true or false; after a false, error() says why.
 */
public final class OctagonClipWriter {
    private static final long WAIT_US = 10000; // 10 ms
    private MediaCodec codec;
    private MediaMuxer muxer;
    private final MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
    private int track = -1, width, height, fps;
    private boolean muxing;
    private long frames;
    private String path, error = "";

    public String error() {
        return error;
    }

    public boolean begin(String path, int width, int height, int fps) {
        release();
        this.path = path;
        this.width = width;
        this.height = height;
        this.fps = fps;
        frames = 0;
        error = "";
        try {
            new File(path).delete();
            MediaFormat format = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, width, height);
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
            format.setInteger(MediaFormat.KEY_BIT_RATE, 6000000);
            format.setInteger(MediaFormat.KEY_FRAME_RATE, fps);
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);
            codec = MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_VIDEO_AVC);
            codec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            codec.start();
            muxer = new MediaMuxer(path, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            return true;
        } catch (Exception e) {
            fail(e);
            release();
            return false;
        }
    }

    public boolean frame(byte[] i420) {
        if (codec == null) {
            error = "The video was not started.";
            return false;
        }
        try {
            int index = takeInput();
            if (index < 0) {
                error = "The video encoder is not taking frames.";
                return false;
            }
            Image image = codec.getInputImage(index);
            if (image == null) {
                error = "The video encoder has no picture to fill.";
                return false;
            }
            Image.Plane[] planes = image.getPlanes();
            int ySize = width * height, cw = width / 2, ch = height / 2;
            copyPlane(planes[0], i420, 0, width, height);
            copyPlane(planes[1], i420, ySize, cw, ch);
            copyPlane(planes[2], i420, ySize + cw * ch, cw, ch);
            codec.queueInputBuffer(index, 0, ySize * 3 / 2, frames * 1000000L / fps, 0);
            frames++;
            drain(false);
            return true;
        } catch (Exception e) {
            fail(e);
            return false;
        }
    }

    public boolean end() {
        if (codec == null) {
            error = "The video was not started.";
            return false;
        }
        try {
            int index = takeInput();
            if (index < 0) {
                error = "The video encoder did not finish.";
                release();
                return false;
            }
            codec.queueInputBuffer(index, 0, 0, frames * 1000000L / fps, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            if (!drain(true)) {
                error = "The video encoder did not finish.";
                release();
                return false;
            }
            if (!muxing) {
                error = "The video had no frames.";
                release();
                return false;
            }
            muxer.stop();
            release();
            return true;
        } catch (Exception e) {
            fail(e);
            release();
            return false;
        }
    }

    public void cancel() {
        release();
        if (path != null) new File(path).delete();
    }

    /** An input buffer to fill, waiting up to about two seconds (and taking what the encoder has made meanwhile). */
    private int takeInput() {
        for (int tries = 0; tries < 200; tries++) {
            int index = codec.dequeueInputBuffer(WAIT_US);
            if (index >= 0) return index;
            drain(false);
        }
        return -1;
    }

    /** Puts what the encoder has made into the file; with toTheEnd, everything up to the end of the stream (false if it never came). */
    private boolean drain(boolean toTheEnd) {
        int idle = 0;
        while (true) {
            int out = codec.dequeueOutputBuffer(info, toTheEnd ? WAIT_US : 0);
            if (out == MediaCodec.INFO_TRY_AGAIN_LATER) {
                if (!toTheEnd || ++idle > 300) return false;
                continue;
            }
            if (out == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                if (!muxing) {
                    track = muxer.addTrack(codec.getOutputFormat());
                    muxer.start();
                    muxing = true;
                }
                continue;
            }
            if (out < 0) continue;
            idle = 0;
            ByteBuffer data = codec.getOutputBuffer(out);
            boolean config = (info.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) != 0; // already in the format the muxer was given
            if (data != null && info.size > 0 && !config && muxing) {
                data.position(info.offset);
                data.limit(info.offset + info.size);
                muxer.writeSampleData(track, data, info);
            }
            codec.releaseOutputBuffer(out, false);
            if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) return true;
        }
    }

    /** One plane of the frame into the encoder's picture, whatever its layout (planar, or U and V interleaved). */
    private static void copyPlane(Image.Plane plane, byte[] src, int offset, int w, int h) {
        ByteBuffer buf = plane.getBuffer();
        int rowStride = plane.getRowStride(), pixelStride = plane.getPixelStride();
        int base = buf.position();
        if (pixelStride == 1) {
            for (int y = 0; y < h; y++) {
                buf.position(base + y * rowStride);
                buf.put(src, offset + y * w, w);
            }
        } else {
            for (int y = 0; y < h; y++) {
                int row = base + y * rowStride, from = offset + y * w;
                for (int x = 0; x < w; x++) buf.put(row + x * pixelStride, src[from + x]);
            }
        }
    }

    private void fail(Exception e) {
        String m = e.getMessage();
        error = e.getClass().getSimpleName() + (m != null ? ": " + m : "");
    }

    private void release() {
        if (codec != null) {
            try {
                codec.stop();
            } catch (Exception ignored) {
            }
            try {
                codec.release();
            } catch (Exception ignored) {
            }
            codec = null;
        }
        if (muxer != null) {
            try {
                muxer.release();
            } catch (Exception ignored) {
            }
            muxer = null;
        }
        muxing = false;
        track = -1;
    }
}
