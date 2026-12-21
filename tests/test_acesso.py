import time
from datetime import timedelta
from unittest.mock import patch
import unittest
import acesso as a

class User(dict):
    is_logged_in = True


class Acesso(unittest.TestCase):
    def setUp(self):
        self.user = User(email="Admin@example.org", email_verified=True, sub="123",
                         exp=time.time()+600, iss=a.GOOGLE)
        for p in (patch.object(a.st, "user", self.user),
                  patch.object(a.st,"secrets",{"acesso":{"admin_email":"admin@example.org"}})):
            p.start()
            self.addCleanup(p.stop)

    def test_identidade(self):
        self.assertEqual(a.identidade(self.user), "admin@example.org")
        for k,v in (("iss","invalid"), ("exp",0), ("email_verified",False), ("sub","")):
            self.assertIsNone(a.identidade({**self.user,k:v}))

    def test_prazos(self):
        self.assertEqual(a.situacao(a.hoje(),False),"Ativo")
        self.assertEqual(a.situacao(a.hoje()-timedelta(days=1),False),"Vencido")
        self.assertEqual(a.situacao(a.hoje(),True),"Suspenso")

    def test_protecao(self):
        with self.assertRaises(ValueError):
            a.salvar("ADMIN@example.org",a.hoje(),True)
        self.user["email"]="visitante@example.org"
        with self.assertRaises(PermissionError):
            a.salvar("teste@example.org",a.hoje(),False)
        with self.assertRaises(PermissionError):
            a.listar()

    def test_sessao_suspensa(self):
        with patch.object(a,"consultar",return_value=("Suspenso",a.hoje())), patch.object(a.st,"rerun") as rerun:
            a.vigiar.__wrapped__("admin@example.org")
            rerun.assert_called_once()

if __name__ == "__main__":
    unittest.main()
