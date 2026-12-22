"""Verifica a importação de AVIF no editor e no seletor móvel."""
import io
import unittest

from PIL import Image
import atomica_editor as editor
import mobile_upload as mobile


class TestImportacaoAVIF(unittest.TestCase):
    def test_arte_e_fundo(self):
        arquivo = io.BytesIO()
        arquivo.name = "arte.AVIF"
        Image.new("RGBA", (512, 320), (40, 80, 120, 128)).save(arquivo, "AVIF")
        dados = arquivo.getvalue()
        digest, miniatura = editor.prepare_uploaded_artwork(arquivo.name, dados)
        self.assertTrue(miniatura.startswith("data:image/"))
        self.assertEqual(editor.get_image_dimensions(digest, dados), (512, 320))
        imagem = editor.load_image(dados)
        self.assertEqual(imagem.size, (512, 320))
        self.assertAlmostEqual(imagem.getpixel((0, 0))[3], 128, delta=2)
        self.assertEqual(editor.load_image_preview(digest, dados, 256).size, (256, 160))
        self.assertEqual(editor._prepare_batch_custom_background_upload(arquivo),
                         (dados, digest, arquivo.name))

    def test_seletor_movel(self):
        self.assertIn(".avif", mobile.ALLOWED_EXTENSIONS)
        self.assertIn("image/avif", mobile._mobile_upload_html("teste"))


if __name__ == "__main__":
    unittest.main()
